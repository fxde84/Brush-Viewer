using System;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace BrushViewer
{
    internal sealed class AboutWindow
    {
        private readonly Window window;
        private readonly TextBlock state, latest;
        private readonly Button check, install;
        private readonly bool unsavedPack;
        private readonly CancellationTokenSource download = new CancellationTokenSource();
        private ReleaseUpdate release;
        private bool restarted;

        internal AboutWindow(Window owner, Task<ReleaseUpdate> startup, Func<Task<ReleaseUpdate>> refresh,
            Action<Uri> browser, bool unsavedPack)
        {
            this.unsavedPack = unsavedPack;
            using (var stream = typeof(AboutWindow).Assembly.GetManifestResourceStream("BrushViewer.AboutWindow.xaml"))
                window = (Window)XamlReader.Load(stream);
            window.Owner = owner;
            window.Icon = owner.Icon;
            window.Resources.MergedDictionaries.Add(owner.Resources);
            window.SourceInitialized += delegate { AtelierTheme.UpdateNativeTitleBar(window); };
            window.MaxHeight = SystemParameters.WorkArea.Height;
            window.MaxWidth = SystemParameters.WorkArea.Width;
            window.Closed += delegate { download.Cancel(); };
            Get<TextBlock>("Current").Text = ReleaseUpdateChecker.AppVersion;
            state = Get<TextBlock>("UpdateState");
            latest = Get<TextBlock>("Latest");
            check = Get<Button>("Check");
            install = Get<Button>("Install");
            check.Click += async delegate { await DisplayAsync(refresh()); };
            install.Click += Install;
            Get<Button>("Repository").Click += delegate { Open(browser, ""); };
            Get<Button>("Releases").Click += delegate { Open(browser, "/releases"); };
            Get<Button>("License").Click += delegate
            {
                using (var reader = new StreamReader(typeof(AboutWindow).Assembly.GetManifestResourceStream("BrushViewer.License")))
                    MessageBox.Show(window, reader.ReadToEnd(), AppText.Get("LicenseTitle"));
            };

            string current = ReleaseUpdateChecker.AppVersion;
            AddEntry(current.EndsWith("+dev", StringComparison.Ordinal) ? AppText.Get("HistoryDev") : "v" + current, "ChangesDev");
            foreach (var version in new[] { "0.6.0", "0.5.1", "0.5.0", "0.4.1", "0.4.0", "0.3.0", "0.1.1" })
                AddEntry("v" + version, "Changes" + version.Replace(".", ""));
            window.Loaded += async delegate { await DisplayAsync(startup ?? refresh()); };
        }

        private T Get<T>(string name) where T : class { return (T)window.FindName(name); }

        internal bool ShowDialog()
        {
            try { window.ShowDialog(); }
            finally { download.Dispose(); }
            return restarted;
        }

        private void AddEntry(string title, string key)
        {
            var history = Get<StackPanel>("History");
            history.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0,12,0,3) });
            var body = new TextBlock { Text = AppText.Get(key), TextWrapping = TextWrapping.Wrap, LineHeight = 19 };
            body.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            history.Children.Add(body);
        }

        private void Open(Action<Uri> browser, string path)
        {
            try { browser(new Uri(ReleaseUpdate.Repository + path)); }
            catch (Win32Exception) { state.Text = AppText.Get("AboutBrowserFailed"); }
            catch (InvalidOperationException) { state.Text = AppText.Get("AboutBrowserFailed"); }
        }

        private async Task DisplayAsync(Task<ReleaseUpdate> result)
        {
            check.IsEnabled = false;
            install.Visibility = Visibility.Collapsed;
            latest.Text = "—";
            state.Text = AppText.Get("CheckingUpdates");
            release = await result;
            if (!window.IsVisible) return;
            check.IsEnabled = true;
            if (release == null)
            {
                state.Text = AppText.Get("UpdateUnavailable");
                return;
            }
            latest.Text = release.VersionLabel;
            if (!release.IsNewer)
            {
                state.Text = AppText.Get(release.IsOlder ? "UpdateAhead" : "UpdateCurrent");
                return;
            }
            state.Text = AppText.Get("UpdateAvailable", release.VersionLabel);
            if (release.Download == null) state.Text += " " + AppText.Get("UpdateManual");
            else if (unsavedPack) state.Text += " " + AppText.Get("UpdateSavePack");
            else install.Visibility = Visibility.Visible;
        }

        private async void Install(object sender, RoutedEventArgs args)
        {
            if (release == null || release.Download == null || unsavedPack || !check.IsEnabled) return;
            string path = typeof(AboutWindow).Assembly.Location;
            if (MessageBox.Show(window, AppText.Get("UpdateConfirm", release.VersionLabel, path), Program.AppName,
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;

            check.IsEnabled = install.IsEnabled = false;
            state.Text = AppText.Get("UpdateDownloading");
            var token = download.Token;
            try
            {
                byte[] data = await PortableUpdate.DownloadAsync(release, token);
                if (token.IsCancellationRequested) return;
                PortableUpdate.Install(release, data, path, PortableUpdate.Restart);
                restarted = true;
                window.Close();
            }
            catch (Exception ex)
            {
                if (token.IsCancellationRequested) return;
                string reason = ex is InvalidDataException ? AppText.Get("UpdateInvalid")
                    : ex is OperationCanceledException ? AppText.Get("UpdateTimeout") : ex.Message;
                state.Text = AppText.Get("UpdateFailed", reason);
                check.IsEnabled = install.IsEnabled = true;
            }
        }
    }
}
