using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using Microsoft.Win32;

namespace BrushViewer
{
    internal sealed class PresetView
    {
        private readonly Window owner;
        private readonly FrameworkElement view;
        private readonly ListBox cards, order;
        private readonly TextBox name, search;
        private readonly Action begin, finish;
        private readonly Func<bool> closing;
        private readonly Action<string> status;
        private readonly ObservableCollection<PresetCard> presets = new ObservableCollection<PresetCard>();
        private bool hasProcreate, hasOtherPresets;
        private readonly ObservableCollection<ProcreateBrush> chosen = new ObservableCollection<ProcreateBrush>();
        internal int Count { get { return presets.Count; } }
        internal long PreviewBytes { get; private set; }
        internal bool Active;

        internal PresetView(Window owner, Action showTips, Action clear, Action begin, Action finish, Func<bool> closing, Action<string> status)
        {
            this.owner = owner;
            this.begin = begin;
            this.finish = finish;
            this.closing = closing;
            this.status = status;
            using (var stream = typeof(PresetView).Assembly.GetManifestResourceStream("BrushViewer.PresetView.xaml"))
                view = (FrameworkElement)XamlReader.Load(stream);
            ((ContentControl)owner.FindName("ProcreateHost")).Content = view;
            cards = Get<ListBox>("Cards");
            order = Get<ListBox>("Order");
            name = Get<TextBox>("SetName");
            search = Get<TextBox>("Search");
            var filtered = CollectionViewSource.GetDefaultView(presets);
            cards.ItemsSource = filtered;
            order.ItemsSource = chosen;
            filtered.Filter = item =>
            {
                var brush = (PresetCard)item;
                string term = search.Text.Trim();
                return brush.Name.IndexOf(term, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                    brush.Source.IndexOf(term, StringComparison.CurrentCultureIgnoreCase) >= 0;
            };
            search.TextChanged += delegate
            {
                filtered.Refresh();
                UpdateConversion();
                if (cards.SelectedIndex < 0 && cards.Items.Count > 0) cards.SelectedIndex = 0;
            };
            Get<Button>("Convert").Click += delegate
            {
                try
                {
                    var visible = cards.Items.OfType<AbrBrush>().ToArray();
                    if (visible.Length == 0) return;
                    new ConversionWindow(owner, KritaPlan.Create(visible),
                        Array.IndexOf(visible, cards.SelectedItem as AbrBrush), status).Show();
                }
                catch (Exception ex) { Report(ex); }
            };
            Get<Button>("ResourcesView").Click += delegate { showTips(); };
            Get<Button>("Clear").Click += delegate { clear(); };
            Get<Button>("Up").Click += delegate { Move(-1); };
            Get<Button>("Down").Click += delegate { Move(1); };
            Get<Button>("Export").Click += async delegate { await Export(); };
            order.SelectionChanged += delegate { UpdateButtons(); };
            name.TextChanged += delegate { UpdateButtons(); };
            Get<ItemsControl>("ResourcesList").AddHandler(Button.ClickEvent, new RoutedEventHandler(ResourceClick));
            UpdateButtons();
        }

        private void UpdateConversion()
        {
            Get<Button>("Convert").Visibility = cards.Items.OfType<AbrBrush>().Any() ? Visibility.Visible : Visibility.Collapsed;
        }

        private T Get<T>(string id) where T : class { return (T)view.FindName(id); }

        internal void Add(ProcreateLibrary library)
        {
            hasProcreate = true;
            UpdateLayout();
            foreach (var brush in library.Presets)
            {
                brush.PropertyChanged += MarkChanged;
                presets.Add(brush);
            }
            PreviewBytes += library.PreviewBytes;
            if (cards.SelectedIndex < 0 && cards.Items.Count > 0) cards.SelectedIndex = 0;
        }

        internal void Add(System.Collections.Generic.IEnumerable<PresetCard> brushes, long previewBytes)
        {
            hasOtherPresets = true;
            UpdateLayout();
            foreach (var brush in brushes) presets.Add(brush);
            UpdateConversion();
            PreviewBytes += previewBytes;
            if (cards.SelectedIndex < 0 && cards.Items.Count > 0) cards.SelectedIndex = 0;
        }

        internal void FocusSearch() { search.Focus(); search.SelectAll(); }

        private void UpdateLayout()
        {
            string key = hasOtherPresets ? "PresetCards" : "PcBrushes";
            Get<TextBlock>("Title").SetResourceReference(TextBlock.TextProperty, key);
            ((Button)owner.FindName("ProcreateViewButton")).SetResourceReference(Button.ContentProperty, key);
            Get<Grid>("SetControls").Visibility = hasProcreate ? Visibility.Visible : Visibility.Collapsed;
            Get<RowDefinition>("SetRow").Height = hasProcreate ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;
        }

        private void MarkChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            var brush = (ProcreateBrush)sender;
            if (brush.Marked)
            {
                chosen.Add(brush);
                order.SelectedItem = brush;
            }
            else chosen.Remove(brush);
            UpdateButtons();
        }

        internal bool SelectPreset(CatalogBrush brush)
        {
            var preset = presets.Where(p => String.Equals(p.SourcePath, brush.PathLabel, StringComparison.OrdinalIgnoreCase)
                && p.Fingerprint == brush.Source.Fingerprint).ElementAtOrDefault(brush.Index);
            if (preset == null || preset.Identity != brush.Identity) return false;
            search.Clear();
            cards.SelectedItem = preset;
            cards.ScrollIntoView(preset);
            return true;
        }

        internal void Clear()
        {
            hasProcreate = hasOtherPresets = false;
            foreach (var brush in presets.OfType<ProcreateBrush>()) brush.PropertyChanged -= MarkChanged;
            chosen.Clear();
            presets.Clear();
            UpdateConversion();
            PreviewBytes = 0;
            name.Clear();
            search.Clear();
            Active = false;
        }

        internal void RefreshLanguage()
        {
            cards.Items.Refresh();
            Get<ItemsControl>("ResourcesList").Items.Refresh();
            Get<ItemsControl>("Settings").Items.Refresh();
        }

        private void Move(int delta)
        {
            int from = order.SelectedIndex, to = from + delta;
            if (from < 0 || to < 0 || to >= chosen.Count) return;
            chosen.Move(from, to);
            order.SelectedIndex = to;
            order.ScrollIntoView(chosen[to]);
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            int index = order.SelectedIndex;
            Get<Button>("Up").IsEnabled = index > 0;
            Get<Button>("Down").IsEnabled = index >= 0 && index < chosen.Count - 1;
            Get<Button>("Export").IsEnabled = chosen.Count > 0 && !String.IsNullOrWhiteSpace(name.Text);
        }

        private SaveFileDialog Destination(string title, string file, string extension)
        {
            var dialog = new SaveFileDialog { Title = title, FileName = BrushImages.SafeName(file) + extension,
                DefaultExt = extension, AddExtension = true, Filter = extension + "|*" + extension, OverwritePrompt = true };
            dialog.FileOk += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                if (String.Equals(Path.GetExtension(dialog.FileName), extension, StringComparison.OrdinalIgnoreCase)) return;
                e.Cancel = true;
                MessageBox.Show(owner, AppText.Get("ChooseExtension", extension), title);
            };
            return dialog;
        }

        private async void ResourceClick(object sender, RoutedEventArgs e)
        {
            var button = e.OriginalSource as Button;
            var resource = button == null ? null : button.DataContext as PresetResource;
            if (resource == null || !resource.Embedded) return;
            if ((string)button.Tag == "InspectResource") { DetailWindow.Show(owner, resource.Tip, resource.ResourceRole == "texture"); return; }
            var card = cards.SelectedItem as AbrBrush;
            string name = card == null ? resource.Tip.Name : card.Name;
            if (card != null && resource.ResourceRole == "texture") name += " - " + AppText.Get("ConvertTexture");
            if (card != null && resource.ResourceRole == "dual/tip") name += " - " + AppText.Get("SutTip", 2);
            var dialog = Destination(AppText.Get("PcSavePng"), name, ".png");
            if (dialog.ShowDialog(owner) != true) return;
            bool overwrite = File.Exists(dialog.FileName);
            begin();
            try
            {
                await Task.Run(() => BrushImages.Save(resource.Tip, dialog.FileName, BrushImageFormat.Png, overwrite));
                status(dialog.FileName);
            }
            catch (Exception ex) { Report(ex); }
            finally { finish(); }
        }

        internal async Task Export()
        {
            if (!hasProcreate || !Get<Button>("Export").IsEnabled || !view.IsEnabled) return;
            string title = name.Text.Trim();
            var selection = chosen.ToArray();
            string prepared = null;
            begin();
            try
            {
                status(AppText.Get("PcPreparing"));
                prepared = await Task.Run(() => ProcreateSet.Prepare(selection, title));
                if (closing()) return;
                var dialog = Destination(AppText.Get("PcExport"), title, ".brushset");
                if (dialog.ShowDialog(owner) != true) { status(AppText.Get("OperationCanceled")); return; }
                string target = dialog.FileName;
                bool overwrite = File.Exists(target);
                await Task.Run(() => BrushImages.SaveOutput(target, overwrite, output =>
                {
                    using (var input = File.OpenRead(prepared)) input.CopyTo(output);
                }));
                status(target);
            }
            catch (Exception ex) { Report(ex); }
            finally
            {
                try { if (prepared != null) File.Delete(prepared); }
                finally { finish(); }
            }
        }

        private void Report(Exception ex)
        {
            status(AppText.Get("OperationFailed"));
            if (!closing()) MessageBox.Show(owner, ex.Message, Program.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
