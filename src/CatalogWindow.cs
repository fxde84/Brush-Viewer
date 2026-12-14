using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace BrushViewer
{
    internal sealed class CatalogWindow
    {
        private readonly Window window;
        private readonly string file;
        private readonly TextBox search, tags;
        private readonly CheckBox favorite, favorites;
        private readonly ListBox results;
        private readonly ComboBox folders;
        private readonly SemaphoreSlim previewWorker = new SemaphoreSlim(1);
        private readonly List<string> errors = new List<string>();
        private BrushCatalog catalog;
        private CatalogBrush editing;
        private CancellationTokenSource scan;
        private bool updating;
        private int previewRevision;

        internal static CatalogBrush Choose(Window owner, string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            FileStream lease;
            try { lease = new FileStream(file + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
            catch (IOException) { throw new IOException(AppText.Get("CatalogLocked")); }
            using (lease)
            {
                var dialog = new CatalogWindow(owner, file);
                return dialog.window.ShowDialog() == true ? dialog.editing : null;
            }
        }

        private CatalogWindow(Window owner, string file)
        {
            this.file = file;
            using (var stream = typeof(CatalogWindow).Assembly.GetManifestResourceStream("BrushViewer.CatalogWindow.xaml"))
                window = (Window)XamlReader.Load(stream);
            window.Owner = owner;
            window.Icon = owner.Icon;
            window.Language = owner.Language;
            window.Resources.MergedDictionaries.Add(owner.Resources);
            window.Width = Math.Min(window.Width, SystemParameters.WorkArea.Width);
            window.Height = Math.Min(window.Height, SystemParameters.WorkArea.Height);
            window.SourceInitialized += delegate { AtelierTheme.UpdateNativeTitleBar(window); };
            search = Get<TextBox>("Search");
            tags = Get<TextBox>("Tags");
            favorite = Get<CheckBox>("Favorite");
            favorites = Get<CheckBox>("Favorites");
            results = Get<ListBox>("Results");
            folders = Get<ComboBox>("Folders");
            window.Loaded += async delegate { await Refresh(null, false); };
            window.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                if (scan != null) { scan.Cancel(); e.Cancel = true; }
                else if (!Save()) e.Cancel = true;
            };
            window.Closed += delegate { previewRevision++; };
            Get<Button>("Close").Click += delegate { if (scan == null) window.Close(); else scan.Cancel(); };
            Get<Button>("Refresh").Click += async delegate { await Refresh(null, true); };
            Get<Button>("AddFolder").Click += async delegate
            {
                using (var picker = new Forms.FolderBrowserDialog { Description = AppText.Get("CatalogAdd"), ShowNewFolderButton = false })
                {
                    if (picker.ShowDialog() == Forms.DialogResult.OK) await Refresh(picker.SelectedPath, false);
                }
            };
            Get<Button>("RemoveFolder").Click += delegate { RemoveFolder(); };
            Get<Button>("Errors").Click += delegate
            {
                MessageBox.Show(window, String.Join(Environment.NewLine, errors.Take(15)), AppText.Get("MyCatalog"));
            };
            Get<Button>("Save").Click += delegate { Filter(); };
            var targets = Get<ComboBox>("Targets");
            targets.SelectionChanged += delegate
            {
                Get<Button>("Assign").IsEnabled = targets.SelectedItem != null;
                ShowPreview(targets.SelectedItem as CatalogBrush);
            };
            Get<Button>("Assign").Click += delegate
            {
                var target = targets.SelectedItem as CatalogBrush;
                if (target == null || !Save()) return;
                try
                {
                    catalog.Assign(editing, target, file);
                    editing = null;
                    Filter();
                    if (results.Items.Contains(target)) results.SelectedItem = target;
                }
                catch (Exception ex) { Report(ex); }
            };
            Get<Button>("Open").Click += delegate { Open(); };
            results.MouseDoubleClick += delegate(object sender, MouseButtonEventArgs e)
            {
                if (ItemsControl.ContainerFromElement(results, e.OriginalSource as DependencyObject) != null) Open();
            };
            results.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) Open(); };
            search.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) Open(); };
            tags.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) Filter(); };
            results.SelectionChanged += delegate
            {
                if (updating) return;
                if (Save()) Edit(results.SelectedItem as CatalogBrush);
                else
                {
                    updating = true;
                    results.SelectedItem = editing;
                    updating = false;
                }
            };
            search.TextChanged += delegate { Filter(); };
            favorites.Click += delegate { Filter(); };
            folders.SelectionChanged += delegate { Filter(); };
        }

        private T Get<T>(string name) where T : class { return (T)window.FindName(name); }

        private void Report(Exception ex)
        {
            MessageBox.Show(window, ex.Message, AppText.Get("MyCatalog"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private async Task Refresh(string folder, bool verify)
        {
            if (scan != null || !Save()) return;
            var cancel = scan = new CancellationTokenSource();
            ++previewRevision;
            SetBusy(true);
            errors.Clear();
            try
            {
                catalog = await Task.Run(() =>
                {
                    var next = BrushCatalog.Read(file);
                    bool added = folder != null && !next.Folders.Contains(folder, StringComparer.OrdinalIgnoreCase);
                    if (added) next.Folders.Add(folder);
                    if (next.Refresh(verify, errors, cancel.Token) || added) next.Save(file);
                    return next;
                });
                BindFolders();
            }
            catch (OperationCanceledException) { Get<TextBlock>("Status").Text = AppText.Get("OperationCanceled"); }
            catch (Exception ex) { Report(ex); }
            finally
            {
                scan = null;
                cancel.Dispose();
                SetBusy(false);
                if (catalog == null) window.Close();
            }
        }

        private void SetBusy(bool busy)
        {
            foreach (var id in new[] { "AddFolder", "Refresh", "Folders", "Results", "Editor", "Search", "Favorites", "Errors" })
                Get<FrameworkElement>(id).IsEnabled = !busy;
            Get<Button>("RemoveFolder").IsEnabled = !busy && folders.SelectedIndex > 0;
            Get<Button>("Close").Content = AppText.Get(busy ? "Cancel" : "Close");
            if (busy) Get<TextBlock>("Status").Text = AppText.Get("CatalogScan");
            else Get<FrameworkElement>("Editor").IsEnabled = editing != null;
        }

        private void BindFolders()
        {
            updating = true;
            folders.ItemsSource = new[] { AppText.Get("CatalogAll") }.Concat(catalog.Folders).ToArray();
            folders.SelectedIndex = 0;
            updating = false;
            Get<Button>("Errors").Visibility = errors.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            Get<Button>("Errors").Content = AppText.Get("ViewImportNotes", errors.Count);
            Filter();
        }

        private void RemoveFolder()
        {
            string folder = folders.SelectedItem as string;
            if (folders.SelectedIndex <= 0 || !Save()) return;
            if (MessageBox.Show(window, AppText.Get("CatalogConfirm", folder), AppText.Get("CatalogRemove"),
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            try
            {
                var next = BrushCatalog.Read(file);
                next.RemoveFolder(folder);
                next.Save(file);
                catalog = next;
                BindFolders();
            }
            catch (Exception ex) { Report(ex); }
        }

        private bool Save()
        {
            if (editing == null) return true;
            string value = String.Join(", ", tags.Text.Split(',').Select(t => t.Trim()).Where(t => t.Length > 0)
                .Distinct(StringComparer.CurrentCultureIgnoreCase));
            bool star = favorite.IsChecked == true;
            if (editing.Favorite == star && editing.Tags == value) return true;
            string previousTags = editing.Tags;
            bool previousStar = editing.Favorite;
            editing.Favorite = star;
            editing.Tags = value;
            try { catalog.Save(file); }
            catch (Exception ex)
            {
                editing.Tags = previousTags;
                editing.Favorite = previousStar;
                Report(ex);
                return false;
            }
            updating = true;
            results.Items.Refresh();
            updating = false;
            return true;
        }

        private void Filter()
        {
            if (updating || catalog == null || !Save()) return;
            string term = search.Text.Trim();
            Get<TextBlock>("SearchHint").Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
            bool all = folders.SelectedIndex <= 0;
            Get<Button>("RemoveFolder").IsEnabled = !all;
            string prefix = all ? "" : ((string)folders.SelectedItem).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var found = catalog.Sources.Where(s => s.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .SelectMany(s => s.Brushes).Where(b => b.Matches(term, favorites.IsChecked == true)).ToArray();
            updating = true;
            results.ItemsSource = found;
            results.SelectedItem = found.Contains(editing) ? editing : found.FirstOrDefault();
            updating = false;
            Edit(results.SelectedItem as CatalogBrush);
            var empty = Get<TextBlock>("Empty");
            empty.Visibility = found.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            empty.Text = AppText.Get(catalog.Folders.Count == 0 ? "CatalogEmpty" : "NoSearchResults");
            Get<TextBlock>("Status").Text = AppText.Get("CatalogCount", found.Length,
                catalog.Sources.Sum(s => s.Brushes.Count), catalog.Sources.Count);
        }

        private void Edit(CatalogBrush brush)
        {
            editing = brush;
            tags.Text = brush == null ? "" : brush.Tags;
            favorite.IsChecked = brush != null && brush.Favorite;
            Get<FrameworkElement>("Editor").IsEnabled = brush != null;
            Get<Button>("Open").IsEnabled = brush != null && brush.Available;
            var targets = Get<ComboBox>("Targets");
            var choices = brush == null ? new CatalogBrush[0] : brush.Choices().ToArray();
            targets.ItemsSource = choices;
            targets.SelectedIndex = -1;
            Get<Button>("Assign").IsEnabled = false;
            Get<StackPanel>("Resolve").Visibility = choices.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            ShowPreview(brush);
        }

        private async void ShowPreview(CatalogBrush brush)
        {
            var image = Get<Image>("Preview");
            image.Source = null;
            int request = ++previewRevision;
            if (brush == null || !brush.Available) return;
            await Task.Delay(180);
            if (request != previewRevision) return;
            await previewWorker.WaitAsync();
            try
            {
                if (request != previewRevision) return;
                var preview = await Task.Run(() => IndexedPreview(brush));
                if (request == previewRevision) image.Source = preview;
            }
            catch (Exception ex)
            {
                if (request == previewRevision) Get<TextBlock>("Status").Text = ex.Message;
            }
            finally { previewWorker.Release(); }
        }

        // Used only under previewWorker. Reuse the most recent index across selections.
        private AbrLibrary previewIndex;
        private long previewStamp;
        private BitmapSource IndexedPreview(CatalogBrush brush)
        {
            if (!String.Equals(Path.GetExtension(brush.PathLabel), ".abr", StringComparison.OrdinalIgnoreCase))
                return Preview(brush);
            using (var input = File.OpenRead(brush.PathLabel))
            {
                long stamp = File.GetLastWriteTimeUtc(brush.PathLabel).Ticks;
                if (previewIndex == null || previewIndex.Path != brush.PathLabel ||
                    previewIndex.Hash != brush.Source.Fingerprint || stamp != previewStamp || input.Length != brush.Source.Length)
                {
                    var index = (AbrLibrary)AbrReader.Read(brush.PathLabel);
                    if (index.Hash == null) index.Hash = BrushFiles.Fingerprint(input);
                    if (index.Hash != brush.Source.Fingerprint) throw new IOException(AppText.Get("CatalogStale"));
                    previewIndex = index;
                    previewStamp = stamp;
                }
                return PreviewFromLibrary(previewIndex, brush);
            }
        }

        private static BitmapSource Preview(CatalogBrush brush)
        {
            using (var input = File.OpenRead(brush.PathLabel))
            {
                if (BrushFiles.Fingerprint(input) != brush.Source.Fingerprint) throw new IOException(AppText.Get("CatalogStale"));
                if (String.Equals(Path.GetExtension(brush.PathLabel), ".bundle", StringComparison.OrdinalIgnoreCase))
                    return KritaReader.BundlePreview(input, brush.Index);
                return PreviewFromLibrary(BrushFiles.Read(brush.PathLabel), brush);
            }
        }

        private static BitmapSource PreviewFromLibrary(BrushLibrary library, CatalogBrush brush)
        {
            var presets = library as PresetLibrary;
            if (presets != null && presets.Cards.Any())
            {
                var card = presets.Cards.ElementAt(brush.Index);
                if (card.Identity != brush.Identity) throw new IOException(AppText.Get("CatalogStale"));
                return card.Preview;
            }
            return BrushImages.Render(library.Brushes[brush.Index], 210, Colors.Black);
        }

        private void Open()
        {
            if (editing != null && editing.Available && Save()) window.DialogResult = true;
        }
    }
}
