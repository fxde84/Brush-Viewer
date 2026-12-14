using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace BrushViewer
{
    public sealed class BrushEntry : INotifyPropertyChanged
    {
        private WeakReference thumbnail;
        private readonly bool hasFrameNumber;
        private bool selected, marked, showSource;
        public readonly BrushTip Tip;
        public readonly int Index;
        public string Name { get { return Tip.Name; } }
        public string Size { get { return Tip.Width + " × " + Tip.Height + " px"; } }
        public string Caption
        {
            get
            {
                string text = hasFrameNumber ? AppText.Get("FrameCaption", Index + 1, Size) : Size;
                return showSource ? text + " · " + Path.GetFileName(SourcePath) : text;
            }
        }
        public string MarkLabel { get { return AppText.Get("MarkNamed", Name); } }
        public string ExportName { get; private set; }
        public string SourcePath { get; private set; }
        internal string SourceVariant { get; private set; }
        public BitmapSource Thumb
        {
            get
            {
                if (Tip.MaskSource != null) return AbrMask.Thumbnail(Tip, 260);
                var existing = thumbnail == null ? null : thumbnail.Target as BitmapSource;
                if (existing != null) return existing;
                var image = BrushImages.Render(Tip, 260, Colors.Black);
                thumbnail = new WeakReference(image);
                return image;
            }
        }
        public bool Selected
        {
            get { return selected; }
            set
            {
                if (selected == value) return;
                selected = value;
                NotifyChange("Selected");
            }
        }
        public bool Marked
        {
            get { return marked; }
            set
            {
                if (marked == value) return;
                marked = value;
                NotifyChange("Marked");
            }
        }
        public event PropertyChangedEventHandler PropertyChanged;

        private void NotifyChange(string property)
        {
            var handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(property));
        }

        public BrushEntry(BrushTip tip, int index, int frameDigits = 0)
            : this(tip, index, frameDigits, null, false, null) { }

        internal BrushEntry(BrushTip tip, int index, int frameDigits, string sourcePath, bool showSource, string sourceVariant)
        {
            Tip = tip;
            Index = index;
            SourcePath = sourcePath;
            SourceVariant = sourceVariant;
            hasFrameNumber = frameDigits > 0;
            this.showSource = showSource;
            ExportName = frameDigits > 0 ? (index + 1).ToString("D" + frameDigits) + " - " + Name : Name;
        }

        internal void ShowSource()
        {
            if (showSource) return;
            showSource = true;
            NotifyChange("Caption");
        }

        internal void RefreshLabels()
        {
            NotifyChange("Caption");
            NotifyChange("MarkLabel");
        }
    }

    public sealed class GalleryRow
    {
        public int Columns { get; set; }
        public List<BrushEntry> Items { get; set; }
    }

    public sealed class Workbench
    {
        private enum ExportScope { Current, Marked, Visible, All }
        private readonly MenuItem[] scopeItems;
        private ExportScope activeScope;
        private ExportScope? chosenScope;
        private bool changingMarks;
        private readonly PresetView presetView;
        private readonly BrushPack pack = new BrushPack();
        private readonly ExportResolution resolution;
        private readonly ContextMenu sourceMenu;
        private string selectedSource;
        private readonly TextBox search;
        private readonly ListBox gallery;
        private readonly FrameworkElement dropZone;
        private readonly UIElement dropHighlight;
        private readonly Image preview;
        private readonly RadioButton tipMode;
        private readonly RadioButton strokeMode;
        private readonly RadioButton[] formats;
        private static readonly BrushImageFormat[] exportFormats = (BrushImageFormat[])Enum.GetValues(typeof(BrushImageFormat));
        private readonly MenuItem[] sortItems;
        private static readonly string[] sortKeys = { "FileOrder", "SortByName", "SortLargest" };
        private readonly MenuItem germanItem, englishItem;
        private readonly string languagePath, catalogPath;
        private ResourceDictionary languageResources;
        private readonly SemaphoreSlim previewWorker = new SemaphoreSlim(1);
        private int previewRevision;
        private int sortIndex, columns;
        private BrushEntry selected;
        private readonly List<BrushEntry> entries = new List<BrushEntry>();
        private readonly List<string> sourcePaths = new List<string>();
        private List<BrushEntry> visible = new List<BrushEntry>();
        private List<GalleryRow> rows = new List<GalleryRow>();
        private readonly List<ImportNote> warnings = new List<ImportNote>();
        private bool busy, loadingControls, closed, exporting, closeAfterExport;
        private CancellationTokenSource batchCancel;
        private readonly ReleaseUpdateChecker updateChecker;
        private readonly Action<Uri> openRelease;
        private CancellationTokenSource updateCheckCancel;
        private ReleaseUpdate availableUpdate;
        private Task<ReleaseUpdate> latestCheck;
        public Window Window { get; private set; }

        public Workbench() : this(AtelierTheme.PreferencePath, new ReleaseUpdateChecker(), OpenReleasePage) { }

        internal Workbench(string appearancePath) : this(appearancePath, null, null) { }

        internal Workbench(string appearancePath, ReleaseUpdateChecker updateChecker, Action<Uri> openRelease)
        {
            this.updateChecker = updateChecker;
            this.openRelease = openRelease;
            catalogPath = Path.Combine(Path.GetDirectoryName(appearancePath), "library.json");
            languagePath = Path.Combine(Path.GetDirectoryName(appearancePath), "language.txt");
            string language = AppPreferences.Read(languagePath);
            AppText.English = language == "en" || (language != "de" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "de");
            var assembly = typeof(Workbench).Assembly;
            using (var stream = assembly.GetManifestResourceStream("BrushViewer.MainWindow.xaml"))
                Window = (Window)XamlReader.Load(stream);
            using (var stream = assembly.GetManifestResourceStream("BrushViewer.Icon"))
                Window.Icon = BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad)
                    .Frames.OrderBy(frame => Math.Abs(frame.PixelWidth - 48)).First();

            var themeToggle = Get<CheckBox>("ThemeToggle");
            bool dark = AtelierTheme.ReadDarkPreference(appearancePath);
            AtelierTheme.Apply(Window, dark);
            ApplyLanguageResources();
            var languageButton = Get<Button>("LanguageButton");
            var languageMenu = CreateMenu(Window, languageButton);
            germanItem = new MenuItem { Header = "Deutsch", IsCheckable = true };
            englishItem = new MenuItem { Header = "English", IsCheckable = true };
            languageMenu.Items.Add(germanItem);
            languageMenu.Items.Add(englishItem);
            germanItem.Click += delegate { SwitchLanguage(false); };
            englishItem.Click += delegate { SwitchLanguage(true); };
            UpdateLanguageMenu();
            UpdatePackButton();
            themeToggle.IsChecked = dark;
            themeToggle.Click += delegate
            {
                bool enabled = themeToggle.IsChecked == true;
                AtelierTheme.Apply(Window, enabled);
                AtelierTheme.SavePreference(appearancePath, enabled);
            };

            var area = SystemParameters.WorkArea;
            Window.Width = Math.Min(Window.Width, area.Width);
            Window.Height = Math.Min(Window.Height, area.Height);
            Window.MinWidth = Math.Min(Window.MinWidth, area.Width);
            Window.MinHeight = Math.Min(Window.MinHeight, area.Height);
            gallery = Get<ListBox>("Gallery");
            dropZone = Get<FrameworkElement>("DropZone");
            dropHighlight = Get<UIElement>("DropHighlight");
            search = Get<TextBox>("SearchBox");
            preview = Get<Image>("PreviewImage");
            tipMode = Get<RadioButton>("TipMode");
            strokeMode = Get<RadioButton>("StrokeMode");
            formats = exportFormats.Select(format => Get<RadioButton>("Format" + format)).ToArray();
            foreach (var f in formats) f.Checked += delegate { UpdateExportControls(); };
            sortItems = BuildSortMenu();
            sourceMenu = CreateMenu(Window, Get<Button>("SourceButton"));
            scopeItems = BuildScopeMenu();
            resolution = new ExportResolution(Window, "", UpdateExportScope);
            tipMode.Checked += delegate { RefreshPreview(); };
            strokeMode.Checked += delegate { RefreshPreview(); };
            search.TextChanged += delegate
            {
                Get<TextBlock>("SearchHint").Visibility = String.IsNullOrEmpty(search.Text) ? Visibility.Visible : Visibility.Hidden;
                if (!loadingControls) ApplyFilter();
            };
            gallery.SizeChanged += delegate { if (GetColumns() != columns) Reflow(); };
            gallery.AddHandler(Button.ClickEvent, new RoutedEventHandler(TileClick));
            gallery.PreviewMouseDoubleClick += delegate(object sender, MouseButtonEventArgs e)
            {
                var tile = TileAt(e.OriginalSource as DependencyObject);
                if (tile != null) { Select(tile.DataContext as BrushEntry, false); Inspect(); e.Handled = true; }
            };
            presetView = new PresetView(Window, delegate { presetView.Active = false; UpdateLibrary(); }, ClearLibrary,
                BeginExport, FinishExport, () => closeAfterExport || closed, Status);
            Get<Button>("ProcreateViewButton").Click += delegate { presetView.Active = true; UpdateLibrary(); };
            Get<Button>("CatalogButton").Click += async delegate { await BrowseCatalog(); };
            Get<Button>("DropCatalogButton").Click += async delegate { await BrowseCatalog(); };
            Get<Button>("OpenButton").Click += delegate { OpenDialog(); };
            Get<Button>("DropOpenButton").Click += delegate { OpenDialog(); };
            Get<Button>("ClearLibraryButton").Click += delegate { ClearLibrary(); };
            Get<Button>("PackButton").Click += delegate { PackWindow.Show(Window, pack); };
            Get<Button>("AddToPackButton").Click += delegate { if (selected != null) AddToPack(new[] { selected }); };
            Get<Button>("CompareStrokesButton").Click += delegate
            {
                if (busy) return;
                var pair = entries.Where(entry => entry.Marked).Take(3).ToArray();
                if (pair.Length == 2) StrokeComparison.Show(Window, pair[0], pair[1]);
            };
            Get<Button>("AddMarksToPackButton").Click += delegate { AddToPack(entries.Where(entry => entry.Marked)); };
            pack.Items.CollectionChanged += delegate { UpdatePackButton(); };
            Get<Button>("ExportButton").Click += delegate
            {
                if (activeScope == ExportScope.Current) SaveDialog();
                else BatchDialog(activeScope);
            };
            Get<Button>("ClearMarksButton").Click += delegate { SetMarks(entries, false); };
            Get<Button>("InspectButton").Click += delegate { Inspect(); };
            Get<Button>("CancelButton").Click += delegate { if (batchCancel != null) batchCancel.Cancel(); };
            Get<Button>("WarningsButton").Click += delegate { ShowWarnings(); };
            Get<Button>("MinButton").Click += delegate { SystemCommands.MinimizeWindow(Window); };
            Get<Button>("MaxButton").Click += delegate
            {
                if (Window.WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(Window);
                else SystemCommands.MaximizeWindow(Window);
            };
            Get<Button>("CloseButton").Click += delegate { Window.Close(); };
            Window.Closing += delegate(object sender, CancelEventArgs e)
            {
                if (!exporting) return;
                e.Cancel = true;
                closeAfterExport = true;
                if (batchCancel != null) batchCancel.Cancel();
                Status(AppText.Get("CloseAfterSave"));
            };
            Window.Closed += delegate
            {
                closed = true;
                AbrMask.Clear();
                ++previewRevision;
                if (batchCancel != null) batchCancel.Cancel();
                if (updateCheckCancel != null) updateCheckCancel.Cancel();
            };
            Get<TextBlock>("RunningVersion").Text = "v" + ReleaseUpdateChecker.AppVersion;
            Get<Button>("AboutButton").Click += ShowAbout;
            Get<Button>("ViewUpdateButton").Click += ShowAbout;
            Get<Button>("OpenUpdateButton").Click += delegate { OpenUpdateRelease(); };
            Get<Button>("LaterUpdateButton").Click += delegate
            {
                availableUpdate = null;
                Get<Border>("UpdateBanner").Visibility = Visibility.Collapsed;
            };
            if (updateChecker != null) Window.Loaded += CheckForUpdateOnLoad;
            Window.PreviewKeyDown += OnKeyDown;
            Window.PreviewDragEnter += OnDragOver;
            Window.PreviewDragOver += OnDragOver;
            Window.PreviewDragLeave += delegate { dropHighlight.Visibility = Visibility.Collapsed; };
            Window.PreviewDrop += OnDrop;
            Window.SizeChanged += delegate
            {
                double width = Window.ActualWidth;
                Get<ColumnDefinition>("InspectorColumn").Width = new GridLength(width >= 1080 ? 360 : width >= 940 ? 330 : 294);
            };
            UpdateExportControls();
        }

        private void ShowAbout(object sender, RoutedEventArgs e)
        {
            var about = new AboutWindow(Window, latestCheck, CheckLatestAsync,
                openRelease ?? OpenReleasePage, pack.IsDirty && pack.Items.Count > 0);
            if (about.ShowDialog()) Window.Close();
        }

        private async void CheckForUpdateOnLoad(object sender, RoutedEventArgs e)
        {
            Window.Loaded -= CheckForUpdateOnLoad;
            await CheckLatestAsync();
        }

        private async Task<ReleaseUpdate> CheckLatestAsync()
        {
            if (updateChecker == null) return null;
            using (var cancellation = new CancellationTokenSource())
            {
                updateCheckCancel = cancellation;
                try
                {
                    latestCheck = Task.Run(() => updateChecker.GetLatestAsync(cancellation.Token));
                    var latest = await latestCheck;
                    if (closed) return null;
                    availableUpdate = latest != null && latest.IsNewer ? latest : null;
                    UpdateVersionLabel();
                    Get<Border>("UpdateBanner").Visibility = availableUpdate != null ? Visibility.Visible : Visibility.Collapsed;
                    return latest;
                }
                finally
                {
                    updateCheckCancel = null;
                }
            }
        }

        private void UpdateVersionLabel()
        {
            if (availableUpdate != null)
                Get<TextBlock>("UpdateVersion").Text = AppText.Get("UpdateAvailable", availableUpdate.VersionLabel);
        }

        private void OpenUpdateRelease()
        {
            if (availableUpdate == null) return;
            try
            {
                openRelease(availableUpdate.Page);
            }
            catch (Win32Exception)
            {
                Status(AppText.Get("UpdateBrowserFailed"));
            }
            catch (InvalidOperationException)
            {
                Status(AppText.Get("UpdateBrowserFailed"));
            }
        }

        private static void OpenReleasePage(Uri page)
        {
            using (Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true })) { }
        }

        private T Get<T>(string name) where T : class { return (T)Window.FindName(name); }

        private void ApplyLanguageResources()
        {
            var next = new ResourceDictionary();
            foreach (string key in AppText.Keys) next.Add(key, AppText.Get(key));
            var dictionaries = Window.Resources.MergedDictionaries;
            if (languageResources == null) dictionaries.Add(next);
            else dictionaries[dictionaries.IndexOf(languageResources)] = next;
            languageResources = next;
            Window.Language = XmlLanguage.GetLanguage(AppText.English ? "en-US" : "de-DE");
        }

        private void UpdateLanguageMenu()
        {
            germanItem.IsChecked = !AppText.English;
            englishItem.IsChecked = AppText.English;
            Get<Button>("LanguageButton").Content = AppText.English ? "EN" : "DE";
        }

        private void SwitchLanguage(bool english)
        {
            if (busy) return;
            bool changed = AppText.English != english;
            AppText.English = english;
            bool saved = AppPreferences.Save(languagePath, english ? "en" : "de");
            UpdateLanguageMenu();
            if (changed)
            {
                ApplyLanguageResources();
                UpdateVersionLabel();
                for (int i = 0; i < sortItems.Length; i++) sortItems[i].Header = AppText.Get(sortKeys[i]);
                Get<TextBlock>("SortLabel").Text = AppText.Get(sortKeys[sortIndex]);
                Get<TextBlock>("DropTitle").Text = AppText.Get("DropFiles");
                Get<Button>("LanguageButton").ContextMenu.IsOpen = false;
                foreach (var entry in entries) entry.RefreshLabels();
                presetView.RefreshLanguage();
                UpdatePackButton();
                UpdateLibrary();
            }
            Status(AppText.Get(saved ? "LanguageChanged" : "LanguageNotSaved"));
        }
        private void Status(string message)
        {
            var text = Get<TextBlock>("StatusText");
            text.Text = message;
            text.ToolTip = message;
        }

        public Task StartAsync(string path)
        {
            return String.IsNullOrWhiteSpace(path) ? Task.CompletedTask : OpenAsync(path);
        }

        public Task OpenAsync(string path)
        {
            if (String.IsNullOrWhiteSpace(path)) throw new ArgumentException(AppText.Get("MissingPath"), "path");
            return OpenFilesAsync(new[] { path });
        }

        private static bool IsPngPath(string path)
        {
            return String.Equals(Path.GetExtension(path), ".png", StringComparison.OrdinalIgnoreCase);
        }

        private sealed class LoadedLibrary
        {
            public readonly string Path;
            public readonly BrushLibrary Library;
            public string SourceVariant;
            public bool IsPng { get { return IsPngPath(Path); } }

            public LoadedLibrary(string path, BrushLibrary library) { Path = path; Library = library; }
        }

        private sealed class ImportBatch
        {
            public readonly List<LoadedLibrary> Libraries = new List<LoadedLibrary>();
            public readonly List<ImportNote> Warnings = new List<ImportNote>();
            public BrushTip PngSample;
            public int PngCount;
        }

        private sealed class ImportNote
        {
            public string Message { get; private set; }
            internal readonly string Path, Preview;

            internal ImportNote(string path, string message, string preview = null)
            {
                Path = path;
                Preview = preview;
                Message = System.IO.Path.GetFileName(path) + " · " + message;
            }
        }

        private static ImportBatch ReadFiles(string[] paths, HashSet<string> existingPaths, int totalTips, long totalBytes,
            CancellationToken token = default(CancellationToken), IProgress<int> progress = null)
        {
            var batch = new ImportBatch();
            foreach (string path in paths.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (existingPaths.Contains(path) && !IsPngPath(path)) continue;
                try
                {
                    token.ThrowIfCancellationRequested();
                    var library = BrushFiles.Read(path, token, progress);
                    token.ThrowIfCancellationRequested();
                    long bytes = library.Brushes.Sum(tip => tip.ResidentBytes);
                    var source = library as PresetLibrary;
                    int count = library.Brushes.Count;
                    if (source != null) { bytes += source.PreviewBytes; count += source.Cards.Count(); }
                    if (totalTips + count > BrushPack.MaxTips)
                        throw new InvalidDataException(AppText.Get("LibraryCount"));
                    if (totalBytes + bytes > BrushPack.MaxBytes)
                        throw new InvalidDataException(AppText.Get("LibraryMemory"));
                    var loaded = new LoadedLibrary(path, library);
                    if (loaded.IsPng)
                    {
                        if (batch.PngSample == null) batch.PngSample = BrushPng.PreviewSource(library.Brushes[0]);
                        batch.PngCount++;
                    }
                    batch.Libraries.Add(loaded);
                    totalBytes += bytes;
                    totalTips += count;
                    for (int i = 0; i < library.Warnings.Count; i++)
                    {
                        string previewPath;
                        library.PreviewPaths.TryGetValue(i, out previewPath);
                        batch.Warnings.Add(new ImportNote(path, library.Warnings[i], previewPath));
                    }
                }
                catch (Exception ex)
                {
                    token.ThrowIfCancellationRequested();
                    batch.Warnings.Add(new ImportNote(path, ex.Message));
                }
            }
            return batch;
        }

        public async Task OpenFilesAsync(string[] paths)
        {
            if (busy || paths == null || paths.Length == 0) return;
            SetBusy(true);
            Status(AppText.Get("ReadingBrushes"));
            var cancel = batchCancel = new CancellationTokenSource();
            Get<Button>("CancelButton").Visibility = Visibility.Visible;
            try
            {
                var existingPaths = new HashSet<string>(sourcePaths, StringComparer.OrdinalIgnoreCase);
                int existingTips = entries.Count + presetView.Count;
                long existingBytes = presetView.PreviewBytes + entries.Sum(entry => entry.Tip.ResidentBytes);
                var progress = new Progress<int>(n =>
                {
                    if (!closed && batchCancel == cancel) Status(AppText.Get("AbrProgress", n));
                });
                var batch = await Task.Run(() => ReadFiles(paths, existingPaths, existingTips, existingBytes, cancel.Token, progress));
                cancel.Token.ThrowIfCancellationRequested();
                if (closed) return;
                if (batch.PngSample != null)
                {
                    var choice = PngImportWindow.Choose(Window, batch.PngSample, batch.PngCount);
                    if (choice == null) { Status(AppText.Get("ImportCanceled")); return; }
                    string variant = choice.Mode + (choice.Trim ? "-trim" : "");
                    var existingVariantPaths = new HashSet<string>(entries.Where(entry => entry.SourceVariant == variant)
                        .Select(entry => entry.SourcePath), StringComparer.OrdinalIgnoreCase);
                    batch.Libraries.RemoveAll(library => library.IsPng && existingVariantPaths.Contains(library.Path));
                    await Task.Run(() =>
                    {
                        foreach (var library in batch.Libraries.Where(library => library.IsPng))
                        {
                            library.Library.Brushes[0] = BrushPng.Convert(library.Library.Brushes[0], choice.Mode, choice.Trim);
                            library.SourceVariant = variant;
                        }
                    });
                    if (closed) return;
                }
                if (batch.Libraries.Count == 0)
                {
                    if (batch.Warnings.Count > 0) throw new InvalidDataException(String.Join(Environment.NewLine, batch.Warnings.Take(15).Select(note => note.Message)));
                    Status(AppText.Get("FilesAlreadyLoaded"));
                    return;
                }
                cancel.Token.ThrowIfCancellationRequested();
                AppendLibraries(batch, existingPaths);
            }
            catch (OperationCanceledException) { if (!closed) Status(AppText.Get("ImportCanceled")); }
            catch (Exception ex)
            {
                if (closed) return;
                Status(AppText.Get("OpenFailed"));
                MessageBox.Show(Window, ex.Message, AppText.Get("OpenBrushFiles"), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                batchCancel = null;
                cancel.Dispose();
                if (!closed)
                {
                    Get<Button>("CancelButton").Visibility = Visibility.Collapsed;
                    SetBusy(false);
                }
            }
        }

        private void AppendLibraries(ImportBatch batch, HashSet<string> existingPaths)
        {
            foreach (var loaded in batch.Libraries)
                if (existingPaths.Add(loaded.Path)) sourcePaths.Add(loaded.Path);
            bool multiple = sourcePaths.Count > 1;
            if (multiple)
                foreach (var entry in entries) entry.ShowSource();

            int previousCount = entries.Count;
            int previousPresets = presetView.Count;
            foreach (var loaded in batch.Libraries)
            {
                var native = loaded.Library as ProcreateLibrary;
                if (native != null) presetView.Add(native);
                var abr = loaded.Library as AbrLibrary;
                if (abr != null)
                    foreach (var paper in abr.Patterns.Values)
                        if (paper != null && paper.ColorSource is AbrMask) ((AbrMask)paper.ColorSource).Report = ReportMaskError;
                var source = loaded.Library as PresetLibrary;
                if (native == null && source != null && source.Cards.Any())
                    presetView.Add(source.Cards, source.PreviewBytes);
                bool isPipe = String.Equals(Path.GetExtension(loaded.Path), ".gih", StringComparison.OrdinalIgnoreCase);
                int frameDigits = isPipe ? Math.Max(3, loaded.Library.Brushes.Count.ToString().Length) : 0;
                for (int i = 0; i < loaded.Library.Brushes.Count; i++)
                {
                    var entry = new BrushEntry(loaded.Library.Brushes[i], i, frameDigits, loaded.Path, multiple, loaded.SourceVariant);
                    var mask = entry.Tip.MaskSource as AbrMask;
                    if (mask != null) mask.Report = ReportMaskError;
                    entry.PropertyChanged += OnEntryChanged;
                    entries.Add(entry);
                }
            }
            presetView.Active = presetView.Count > previousPresets;
            warnings.AddRange(batch.Warnings);
            selectedSource = null;
            UpdateLibrary();
            int added = entries.Count - previousCount;
            if (presetView.Active) Status(AppText.Get("PresetsAdded", presetView.Count - previousPresets));
            else Status(added == 0 ? AppText.Get("NoNewTips") :
                AppText.Get(added == 1 ? "TipAdded" : "TipsAdded", added));
        }

        private void ReportMaskError(string message)
        {
            Window.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!closed && entries.Count != 0) Status(AppText.Get("PreviewError", message));
            }));
        }

        private void ClearLibrary()
        {
            if (busy) return;
            foreach (var entry in entries) entry.PropertyChanged -= OnEntryChanged;
            AbrMask.Clear();
            entries.Clear();
            sourcePaths.Clear();
            presetView.Clear();
            selectedSource = null;
            warnings.Clear();
            chosenScope = null;
            loadingControls = true;
            try { search.Clear(); } finally { loadingControls = false; }
            UpdateLibrary();
            Status(AppText.Get("LibraryCleared"));
            Get<Button>("DropOpenButton").Focus();
        }

        private void UpdateLibrary()
        {
            bool libraryOpen = sourcePaths.Count > 0;
            var doc = Get<TextBlock>("LibraryName");
            doc.Text = sourcePaths.Count > 1 ? AppText.Get("FileCount", sourcePaths.Count) : Path.GetFileName(sourcePaths.FirstOrDefault()) ?? "";
            doc.ToolTip = libraryOpen ? String.Join(Environment.NewLine, sourcePaths.Take(30)) : null;
            Window.Title = libraryOpen ? doc.Text + " · " + Program.AppName : Program.AppName;
            var warningButton = Get<Button>("WarningsButton");
            warningButton.Visibility = warnings.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            warningButton.Content = AppText.Get("ViewImportNotes", warnings.Count);
            SetSourceMenu();
            Get<FrameworkElement>("ProcreateHost").Visibility = presetView.Active ? Visibility.Visible : Visibility.Collapsed;
            Get<Button>("CatalogButton").Visibility = libraryOpen ? Visibility.Visible : Visibility.Collapsed;
            Get<Button>("ProcreateViewButton").Visibility = presetView.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            Get<TextBlock>("PositionText").Visibility = presetView.Active ? Visibility.Collapsed : Visibility.Visible;
            Get<FrameworkElement>("LibraryWorkspace").Visibility = libraryOpen && !presetView.Active ? Visibility.Visible : Visibility.Collapsed;
            dropHighlight.Visibility = Visibility.Collapsed;
            dropZone.Visibility = libraryOpen ? Visibility.Collapsed : Visibility.Visible;
            ApplyFilter();
        }

        private void SetSourceMenu()
        {
            Get<Button>("SourceButton").Visibility = sourcePaths.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
            Get<TextBlock>("SourceLabel").Text = selectedSource == null ? AppText.Get("AllSources") : Path.GetFileName(selectedSource);
            sourceMenu.Items.Clear();
            foreach (string path in new[] { (string)null }.Concat(sourcePaths))
            {
                string label = path == null ? AppText.Get("AllSources") : Path.GetFileName(path);
                var item = new MenuItem { Header = label, ToolTip = path, IsCheckable = true, IsChecked = path == selectedSource };
                item.Click += delegate
                {
                    selectedSource = path;
                    Get<TextBlock>("SourceLabel").Text = label;
                    foreach (MenuItem choice in sourceMenu.Items) choice.IsChecked = choice == item;
                    ApplyFilter();
                };
                sourceMenu.Items.Add(item);
            }
        }

        internal static ContextMenu CreateMenu(Window window, Button button)
        {
            var menu = new ContextMenu { PlacementTarget = button, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            menu.Resources.MergedDictionaries.Add(window.Resources);
            menu.Style = (Style)window.FindResource("PopupMenu");
            menu.ItemContainerStyle = (Style)window.FindResource("PopupItem");
            button.ContextMenu = menu;
            button.Click += delegate { menu.IsOpen = true; };
            return menu;
        }

        private MenuItem[] BuildSortMenu()
        {
            var button = Get<Button>("SortButton");
            var menu = CreateMenu(Window, button);
            var items = new MenuItem[sortKeys.Length];
            for (int i = 0; i < items.Length; i++)
            {
                int order = i;
                var item = new MenuItem { Header = AppText.Get(sortKeys[i]), IsCheckable = true, IsChecked = i == 0 };
                item.Click += delegate
                {
                    sortIndex = order;
                    for (int j = 0; j < sortItems.Length; j++) sortItems[j].IsChecked = j == order;
                    ApplyFilter();
                    Get<TextBlock>("SortLabel").Text = AppText.Get(sortKeys[order]);
                };
                items[i] = item;
                menu.Items.Add(item);
            }
            return items;
        }

        private void ApplyFilter()
        {
            string query = search.Text.Trim();
            IEnumerable<BrushEntry> filtered = entries;
            if (selectedSource != null) filtered = filtered.Where(b => b.SourcePath == selectedSource);
            if (query.Length > 0) filtered = filtered.Where(b => b.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0);
            if (sortIndex == 1) filtered = filtered.OrderBy(b => b.Name, StringComparer.CurrentCultureIgnoreCase);
            if (sortIndex == 2) filtered = filtered.OrderByDescending(b => (long)b.Tip.Width * b.Tip.Height);
            visible = filtered.ToList();
            Get<TextBlock>("CountText").Text = visible.Count == entries.Count ? AppText.TipCount(entries.Count) :
                AppText.Get(entries.Count == 1 ? "OneVisibleTip" : "VisibleTips", visible.Count, entries.Count);
            var empty = Get<TextBlock>("EmptyText");
            empty.Visibility = visible.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            empty.Text = entries.Count == 0 ? AppText.Get("NoReadableTips") : AppText.Get("NoSearchResults");
            Reflow();
            Select(selected != null && visible.Contains(selected) ? selected : visible.FirstOrDefault(), true);
        }

        private int GetColumns()
        {
            return Math.Max(1, Math.Min(8, (int)Math.Floor((gallery.ActualWidth - 10) / 210)));
        }

        private void Reflow()
        {
            columns = GetColumns();
            var nextRows = new List<GalleryRow>();
            for (int start = 0; start < visible.Count; start += columns)
                nextRows.Add(new GalleryRow { Columns = columns, Items = visible.GetRange(start, Math.Min(columns, visible.Count - start)) });
            rows = nextRows;
            gallery.ItemsSource = rows;
        }

        private static Button TileAt(DependencyObject target)
        {
            while (target is Visual)
            {
                var button = target as Button;
                if (button != null && button.DataContext is BrushEntry) return button;
                target = VisualTreeHelper.GetParent(target);
            }
            return null;
        }

        private void TileClick(object sender, RoutedEventArgs e)
        {
            var button = e.OriginalSource as Button;
            var entry = button == null ? null : button.DataContext as BrushEntry;
            if (entry == null) return;
            if (Keyboard.Modifiers == ModifierKeys.Control) entry.Marked = !entry.Marked;
            else Select(entry, false);
        }

        private void OnEntryChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "Marked" && !changingMarks) UpdateExportScope();
        }

        private void SetMarks(IEnumerable<BrushEntry> targets, bool mark)
        {
            changingMarks = true;
            try { foreach (var entry in targets) entry.Marked = mark; }
            finally { changingMarks = false; }
            UpdateExportScope();
        }

        private async void AddToPack(IEnumerable<BrushEntry> tips)
        {
            if (busy) return;
            try
            {
                var items = pack.Prepare(tips);
                if (items.Length > 1 && items.Any(item => item.Tip.MaskSource != null))
                {
                    var cancel = batchCancel = new CancellationTokenSource();
                    SetBusy(true);
                    Get<Button>("CancelButton").Visibility = Visibility.Visible;
                    Status(AppText.Get("ReadingBrushes"));
                    try
                    {
                        await Task.Run(() => BrushPack.Resolve(items, cancel.Token));
                        cancel.Token.ThrowIfCancellationRequested();
                    }
                    finally
                    {
                        batchCancel = null;
                        cancel.Dispose();
                        if (!closed)
                        {
                            Get<Button>("CancelButton").Visibility = Visibility.Collapsed;
                            SetBusy(false);
                        }
                    }
                }
                else BrushPack.Resolve(items, CancellationToken.None);
                int added = pack.Append(items);
                Status(added == 0 ? AppText.Get("AlreadyInPack") :
                    AppText.Get(added == 1 ? "TipAddedToPack" : "TipsAddedToPack", added));
            }
            catch (OperationCanceledException) { if (!closed) Status(AppText.Get("ImportCanceled")); }
            catch (Exception ex)
            {
                if (closed) return;
                MessageBox.Show(Window, ex.Message, AppText.Get("OwnBrushPack"), MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void UpdatePackButton()
        {
            Get<TextBlock>("PackLabel").Text = AppText.Get("OwnPackCount", pack.Items.Count);
        }

        private void Select(BrushEntry entry, bool scroll)
        {
            if (selected != null) selected.Selected = false;
            selected = entry;
            if (entry != null) entry.Selected = true;
            Get<TextBlock>("TipName").Text = entry == null ? AppText.Get("NoSelection") : entry.Name;
            Get<TextBlock>("TipSize").Text = entry == null ? "–" : entry.Size;
            int position = visible.IndexOf(entry);
            Get<TextBlock>("PositionText").Text = entry == null ? "" : AppText.Get("TipPosition", position + 1, visible.Count);
            if (scroll && position >= 0 && rows.Count > 0) gallery.ScrollIntoView(rows[position / columns]);
            UpdateExportControls();
            RefreshPreview();
        }

        private async void RefreshPreview()
        {
            int revision = ++previewRevision;
            var entry = selected;
            bool stroke = strokeMode.IsChecked == true;
            preview.Source = entry == null || stroke || entry.Tip.MaskSource != null ? null : entry.Thumb;
            if (entry == null) return;
            await previewWorker.WaitAsync();
            try
            {
                if (closed || revision != previewRevision) return;
                BitmapSource image = await Task.Run(() => stroke ? StrokePreview.Render(entry.Tip) : BrushImages.Render(entry.Tip, 680, Colors.Black));
                if (!closed && revision == previewRevision) preview.Source = image;
            }
            catch (Exception ex) { if (!closed && revision == previewRevision) Status(AppText.Get("PreviewError", ex.Message)); }
            finally { previewWorker.Release(); }
        }

        private void Inspect()
        {
            if (selected != null) DetailWindow.Show(Window, selected.Tip);
        }

        private async Task BrowseCatalog()
        {
            if (busy) return;
            try
            {
                var brush = CatalogWindow.Choose(Window, catalogPath);
                if (brush != null) await OpenCatalogBrush(brush);
            }
            catch (Exception ex)
            {
                if (closed) return;
                Status(ex.Message);
                MessageBox.Show(Window, ex.Message, AppText.Get("LibraryOpenFailed"), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private async Task OpenCatalogBrush(CatalogBrush brush)
        {
            if (busy || !brush.Available) return;
            SetBusy(true);
            Status(AppText.Get("ReadingBrushes"));
            try
            {
                string path = brush.PathLabel;
                var paths = new HashSet<string>(sourcePaths, StringComparer.OrdinalIgnoreCase);
                bool png = IsPngPath(path);
                bool loaded = png ? entries.Any(e => String.Equals(e.SourcePath, path, StringComparison.OrdinalIgnoreCase)
                    && e.SourceVariant == "Color") : paths.Contains(path);
                int count = entries.Count + presetView.Count;
                long bytes = presetView.PreviewBytes + entries.Sum(e => e.Tip.ResidentBytes);
                var batch = await Task.Run(() =>
                {
                    using (var input = File.OpenRead(path))
                    {
                        if (BrushFiles.Fingerprint(input) != brush.Source.Fingerprint)
                            throw new IOException(AppText.Get("CatalogStale"));
                        if (loaded) return null;
                        return ReadFiles(new[] { path }, paths, count, bytes);
                    }
                });
                if (closed) return;
                if (batch != null)
                {
                    if (batch.Libraries.Count == 0) throw new InvalidDataException(batch.Warnings.First().Message);
                    if (png) batch.Libraries[0].SourceVariant = "Color";
                    AppendLibraries(batch, paths);
                }

                if (brush.IsAbrPreset || brush.Identity.StartsWith("pc/", StringComparison.Ordinal) || brush.Identity.StartsWith("sut/", StringComparison.Ordinal) ||
                    brush.Identity.StartsWith("kpp/", StringComparison.Ordinal))
                {
                    if (!presetView.SelectPreset(brush)) throw new InvalidDataException(AppText.Get("CatalogReload"));
                    presetView.Active = true;
                    UpdateLibrary();
                }
                else
                {
                    var entry = entries.FirstOrDefault(e => String.Equals(e.SourcePath, path, StringComparison.OrdinalIgnoreCase) &&
                        e.Index == brush.Index && (!png || e.SourceVariant == "Color"));
                    if (entry == null || (loaded && (entry.Name != brush.Name || CatalogSource.TipIdentity(entry.Tip) != brush.Identity)))
                        throw new InvalidDataException(AppText.Get("CatalogReload"));
                    presetView.Active = false;
                    selectedSource = null;
                    search.Clear();
                    UpdateLibrary();
                    Select(entry, true);
                }
                Status(brush.Name + " · " + brush.FileName);
            }
            finally { if (!closed) SetBusy(false); }
        }

        private async void OpenDialog()
        {
            if (busy) return;
            var dialog = new OpenFileDialog
            {
                Title = AppText.Get("OpenOneOrMore"), CheckFileExists = true, Multiselect = true, DefaultExt = ".abr",
                Filter = AppText.Get("BrushesAndPng") + "|*.abr;*.gbr;*.gih;*.png;*.brush;*.brushset;*.sut;*.kpp;*.bundle|" + AppText.Get("PhotoshopBrushes") + " (*.abr)|*.abr|" +
                    "Krita (*.kpp;*.bundle)|*.kpp;*.bundle|Clip Studio Paint (*.sut)|*.sut|Procreate (*.brush;*.brushset)|*.brush;*.brushset|" +
                    AppText.Get("GimpBrushes") + " (*.gbr;*.gih)|*.gbr;*.gih|" + AppText.Get("PngImages") + " (*.png)|*.png|" + AppText.Get("AllFiles") + " (*.*)|*.*"
            };
            if (dialog.ShowDialog(Window) == true) await OpenFilesAsync(dialog.FileNames);
        }

        private BrushImageFormat CurrentFormat
        {
            get
            {
                for (int i = 0; i < formats.Length; i++)
                    if (formats[i].IsChecked == true) return (BrushImageFormat)i;
                return BrushImageFormat.Png;
            }
        }

        private void UpdateExportControls()
        {
            var fmt = CurrentFormat;
            string note;
            switch (fmt)
            {
                case BrushImageFormat.WebP: note = AppText.Get("LosslessTransparency"); break;
                case BrushImageFormat.Gbr: note = AppText.Get("GimpReusableTip"); break;
                case BrushImageFormat.Bmp: case BrushImageFormat.Jpeg: note = AppText.Get("WhiteBackground"); break;
                default: note = AppText.Get("TransparentBackground"); break;
            }
            Get<TextBlock>("FormatNote").Text = note;
            UpdateExportScope();
            Get<Button>("InspectButton").IsEnabled = selected != null;
            Get<Button>("AddToPackButton").IsEnabled = selected != null && !busy;
            Get<Button>("PackButton").IsEnabled = !busy;
            Get<Button>("ClearLibraryButton").IsEnabled = !busy;
            tipMode.IsEnabled = strokeMode.IsEnabled = selected != null;
        }

        private void SetBusy(bool value)
        {
            busy = value;
            Get<FrameworkElement>("ProcreateHost").IsEnabled = !value;
            Get<Button>("ProcreateViewButton").IsEnabled = !value;
            Get<Button>("CatalogButton").IsEnabled = Get<Button>("DropCatalogButton").IsEnabled = !value;
            Get<Button>("OpenButton").IsEnabled = !value;
            Get<Button>("DropOpenButton").IsEnabled = !value;
            Get<Button>("LanguageButton").IsEnabled = !value;
            Get<Button>("AboutButton").IsEnabled = !value;
            Get<Button>("ViewUpdateButton").IsEnabled = !value;
            Get<TextBlock>("DropTitle").Text = value ? AppText.Get("ReadingBrushes") : AppText.Get("DropFiles");
            UpdateExportControls();
        }

        private void BeginExport()
        {
            exporting = true;
            SetBusy(true);
        }

        private void FinishExport()
        {
            exporting = false;
            if (closed) return;
            SetBusy(false);
            if (closeAfterExport) Window.Close();
        }

        private string FormatTitle(BrushImageFormat format) { return (string)formats[(int)format].Content; }

        private static string FormatPattern(BrushImageFormat format)
        {
            if (format == BrushImageFormat.Jpeg) return "*.jpg;*.jpeg";
            if (format == BrushImageFormat.Tiff) return "*.tif;*.tiff";
            return "*" + BrushImages.Extension(format);
        }

        private static BrushImageFormat? FromExtension(string ext)
        {
            foreach (var format in exportFormats)
                if (FormatPattern(format).Split(';').Contains("*" + ext, StringComparer.OrdinalIgnoreCase)) return format;
            return null;
        }

        private async void SaveDialog()
        {
            int edge;
            if (selected == null || busy || !resolution.TryGetEdge(out edge)) return;
            var entry = selected;
            var initial = CurrentFormat;
            var dialog = new SaveFileDialog
            {
                Title = AppText.Get("SaveBrushTip"), FileName = BrushImages.SafeName(entry.ExportName) + BrushImages.Extension(initial),
                Filter = String.Join("|", exportFormats.Select(choice => FormatTitle(choice) + " (" + FormatPattern(choice) + ")|" + FormatPattern(choice))),
                FilterIndex = (int)initial + 1, AddExtension = true, OverwritePrompt = true
            };
            bool overwrite = false;
            dialog.FileOk += delegate(object sender, CancelEventArgs e)
            {
                var chosenFormat = FromExtension(Path.GetExtension(dialog.FileName));
                if (!chosenFormat.HasValue)
                {
                    e.Cancel = true;
                    MessageBox.Show(Window, AppText.Get("ExportTypeExtension"), AppText.Get("ChooseFileFormat"));
                    return;
                }
                try { BrushScaling.ValidateExportSize(entry.Tip, edge, chosenFormat.Value); }
                catch (InvalidDataException ex)
                {
                    e.Cancel = true;
                    MessageBox.Show(Window, ex.Message, AppText.Get("InvalidExportSize"), MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                overwrite = File.Exists(dialog.FileName);
            };
            if (dialog.ShowDialog(Window) != true) return;
            var format = FromExtension(Path.GetExtension(dialog.FileName)).Value;
            formats[(int)format].IsChecked = true;
            string path = dialog.FileName;
            BeginExport();
            Status(AppText.Get("SavingBrushTip"));
            try
            {
                await Task.Run(() => BrushImages.Save(BrushScaling.Resize(entry.Tip, edge), path, format, overwrite));
                if (!closed) Status(AppText.Get("SavedPath", path));
            }
            catch (Exception ex) { ExportError(ex, AppText.Get("SaveFailed")); }
            finally { FinishExport(); }
        }

        private MenuItem[] BuildScopeMenu()
        {
            var menu = CreateMenu(Window, Get<Button>("ScopeButton"));
            var values = (ExportScope[])Enum.GetValues(typeof(ExportScope));
            var items = new MenuItem[values.Length];
            foreach (ExportScope scope in values)
            {
                var item = new MenuItem { Tag = scope, IsCheckable = true };
                item.Click += delegate(object sender, RoutedEventArgs e)
                {
                    chosenScope = (ExportScope)((MenuItem)sender).Tag;
                    UpdateExportScope();
                };
                items[(int)scope] = item;
                menu.Items.Add(item);
            }
            return items;
        }

        private void UpdateExportScope()
        {
            bool filtered = !String.IsNullOrWhiteSpace(search.Text);
            int marked = entries.Count(b => b.Marked);
            int current = selected == null ? 0 : 1;
            int[] counts = { current, marked, visible.Count, entries.Count };
            string[] names = { AppText.Get("ScopeCurrent"), AppText.Get("ScopeMarked"), AppText.Get("ScopeVisible"), AppText.Get("ScopeAll") };
            if (chosenScope.HasValue && (counts[(int)chosenScope.Value] == 0 ||
                (chosenScope.Value == ExportScope.Visible && !filtered))) chosenScope = null;
            activeScope = chosenScope ?? (marked > 0 ? ExportScope.Marked : filtered ? ExportScope.Visible : ExportScope.Current);

            for (int i = 0; i < scopeItems.Length; i++)
            {
                var item = scopeItems[i];
                item.Header = names[i] + " (" + counts[i] + ")";
                item.IsChecked = i == (int)activeScope;
                item.IsEnabled = counts[i] > 0 && !busy;
                item.Visibility = i == (int)ExportScope.Visible && !filtered ? Visibility.Collapsed : Visibility.Visible;
            }

            int count = counts[(int)activeScope];
            string target = activeScope == ExportScope.Current ? AppText.Get("Tip") :
                activeScope == ExportScope.Visible ? AppText.Get(count == 1 ? "ExportOneResult" : "ExportManyResults", count) :
                AppText.Get(count == 1 ? "ExportOneTarget" : "ExportManyTarget", count);
            var button = Get<Button>("ExportButton");
            bool validSize = resolution.UpdateNote(activeScope == ExportScope.Current && selected != null ? selected.Tip : null);
            button.IsEnabled = count > 0 && !busy && validSize;
            button.ToolTip = AppText.Get("ExportTargetAs", target, FormatTitle(CurrentFormat));
            Get<TextBlock>("ExportLabel").Text = AppText.Get("ExportTarget", target);
            Get<Button>("ScopeButton").IsEnabled = entries.Count > 0 && !busy;
            Get<TextBlock>("ScopeLabel").Text = (string)scopeItems[(int)activeScope].Header;

            Get<FrameworkElement>("MarkSummary").Visibility = marked > 0 ? Visibility.Visible : Visibility.Collapsed;
            Get<Button>("AddMarksToPackButton").IsEnabled = marked > 0 && !busy;
            Get<Button>("CompareStrokesButton").IsEnabled = marked == 2 && !busy;
            int hidden = marked > 0 && filtered ? marked - visible.Count(b => b.Marked) : 0;
            Get<TextBlock>("MarkCountText").Text = AppText.Get("MarkedCount", marked) + (hidden > 0 ? " · " + AppText.Get("HiddenCount", hidden) : "");
        }

        private BrushEntry[] GetBatchEntries(ExportScope scope)
        {
            switch (scope)
            {
                case ExportScope.Marked: return entries.Where(b => b.Marked).ToArray();
                case ExportScope.Visible: return visible.ToArray();
                case ExportScope.All: return entries.ToArray();
                default: throw new ArgumentOutOfRangeException("scope");
            }
        }

        private async void BatchDialog(ExportScope scope)
        {
            int edge;
            if (busy || !resolution.TryGetEdge(out edge)) return;
            var tips = GetBatchEntries(scope);
            if (tips.Length == 0) return;
            var format = CurrentFormat;
            try
            {
                foreach (var entry in tips) BrushScaling.ValidateExportSize(entry.Tip, edge, format);
            }
            catch (InvalidDataException ex) { ExportError(ex, AppText.Get("InvalidExportSize") + "."); return; }
            string destination;
            using (var dialog = new Forms.FolderBrowserDialog())
            {
                dialog.Description = AppText.Get("ChooseExportFolder", AppText.TipCount(tips.Length), FormatTitle(format));
                dialog.ShowNewFolderButton = true;
                if (dialog.ShowDialog(new DialogOwner(Window)) != Forms.DialogResult.OK) return;
                destination = dialog.SelectedPath;
            }
            await ExportBatchAsync(tips, format, destination, edge);
        }

        private async Task ExportBatchAsync(BrushEntry[] tips, BrushImageFormat format, string destination, int edge)
        {
            BeginExport();
            Get<Button>("CancelButton").Visibility = Visibility.Visible;
            int count = 0;
            var cancel = batchCancel = new CancellationTokenSource();
            IProgress<int> progress = new Progress<int>(n =>
            {
                if (!closed && batchCancel == cancel) Status(AppText.Get("ExportProgress", n, tips.Length));
            });
            Status(AppText.Get("ExportProgress", 0, tips.Length));
            try
            {
                await Task.Run(delegate
                {
                    var last = System.Diagnostics.Stopwatch.StartNew();
                    foreach (var entry in tips)
                    {
                        if (cancel.IsCancellationRequested) break;
                        var scaled = BrushScaling.Resize(entry.Tip, edge, cancel.Token);
                        BrushImages.SaveUnique(scaled, destination, format, entry.ExportName);
                        count++;
                        if (last.ElapsedMilliseconds >= 80) { progress.Report(count); last.Restart(); }
                    }
                });
                if (!closed) Status(AppText.Get(count < tips.Length ? "BatchCanceledWithPath" : "BatchSaved", count, tips.Length, destination));
            }
            catch (OperationCanceledException) { if (!closed) Status(AppText.Get("BatchCanceled", count, tips.Length)); }
            catch (Exception ex) { ExportError(ex, AppText.Get("BatchInterrupted", count, tips.Length)); }
            finally
            {
                batchCancel = null;
                cancel.Dispose();
                if (!closed) Get<Button>("CancelButton").Visibility = Visibility.Collapsed;
                FinishExport();
            }
        }

        private sealed class DialogOwner : Forms.IWin32Window
        {
            public IntPtr Handle { get; private set; }
            public DialogOwner(Window window) { Handle = new WindowInteropHelper(window).EnsureHandle(); }
        }

        private void ExportError(Exception ex, string message)
        {
            if (closed) return;
            Status(message);
            MessageBox.Show(Window, message + Environment.NewLine + ex.Message, AppText.Get("ImageExport"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private void ShowWarnings()
        {
            Window dialog;
            using (var stream = typeof(Workbench).Assembly.GetManifestResourceStream("BrushViewer.ImportNotes.xaml"))
                dialog = (Window)XamlReader.Load(stream);
            dialog.Owner = Window;
            dialog.Icon = Window.Icon;
            dialog.Language = Window.Language;
            dialog.Resources.MergedDictionaries.Add(Window.Resources);
            dialog.SourceInitialized += delegate { AtelierTheme.UpdateNativeTitleBar(dialog); };
            var list = (ListBox)dialog.FindName("Notes");
            var area = (FrameworkElement)dialog.FindName("PreviewArea");
            var frame = (FrameworkElement)dialog.FindName("PreviewFrame");
            var caption = (TextBlock)dialog.FindName("PreviewCaption");
            var image = (Image)dialog.FindName("Preview");
            var reader = new SemaphoreSlim(1);
            bool finished = false;
            dialog.Closed += delegate { finished = true; };
            list.ItemsSource = warnings;
            list.SelectionChanged += async delegate
            {
                var note = list.SelectedItem as ImportNote;
                image.Source = null;
                area.Visibility = Visibility.Collapsed;
                if (note == null || note.Preview == null) return;
                await reader.WaitAsync();
                try
                {
                    if (finished || list.SelectedItem != note) return;
                    var thumbnail = await Task.Run(() => ProcreateReader.ReadPreview(note.Path, note.Preview));
                    if (finished || list.SelectedItem != note) return;
                    image.Source = thumbnail;
                    caption.Text = AppText.Get("ProcreatePreview");
                    frame.Visibility = Visibility.Visible;
                    area.Visibility = Visibility.Visible;
                }
                catch (Exception ex)
                {
                    if (finished || list.SelectedItem != note) return;
                    caption.Text = AppText.Get("PreviewError", ex.Message);
                    frame.Visibility = Visibility.Collapsed;
                    area.Visibility = Visibility.Visible;
                }
                finally { reader.Release(); }
            };
            list.SelectedIndex = 0;
            dialog.ShowDialog();
        }

        private static string[] DroppedFiles(DragEventArgs e)
        {
            return e.Data.GetDataPresent(DataFormats.FileDrop) ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;
        }

        private void OnDragOver(object sender, DragEventArgs e)
        {
            var files = DroppedFiles(e);
            bool canDrop = !busy && IsBrushDrop(files) && (e.AllowedEffects & DragDropEffects.Copy) != 0;
            dropHighlight.Visibility = canDrop && dropZone.Visibility == Visibility.Visible ? Visibility.Visible : Visibility.Collapsed;
            if (files == null) return;
            e.Effects = canDrop ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private static bool IsBrushDrop(string[] files)
        {
            return files != null && files.Any(BrushFiles.IsSupported);
        }

        private async void OnDrop(object sender, DragEventArgs e)
        {
            dropHighlight.Visibility = Visibility.Collapsed;
            var files = DroppedFiles(e);
            if (files == null) return;
            e.Handled = true;
            e.Effects = DragDropEffects.None;
            if (busy || (e.AllowedEffects & DragDropEffects.Copy) == 0) return;
            if (!IsBrushDrop(files)) { Status(AppText.Get("SupportedDropHint")); return; }
            e.Effects = DragDropEffects.Copy;
            await OpenFilesAsync(files);
        }

        private async void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && batchCancel != null) { batchCancel.Cancel(); e.Handled = true; return; }
            if (Keyboard.Modifiers == ModifierKeys.Control)
            {
                if (e.Key == Key.O) OpenDialog();
                else if (e.Key == Key.S && presetView.Active) { e.Handled = true; await presetView.Export(); }
                else if (e.Key == Key.S) SaveDialog();
                else if (e.Key == Key.F && presetView.Active) presetView.FocusSearch();
                else if (e.Key == Key.F && search.IsVisible) { search.Focus(); search.SelectAll(); }
                else if (e.Key == Key.A && gallery.IsKeyboardFocusWithin) SetMarks(visible, true);
                else return;
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Escape && search.IsKeyboardFocusWithin) { search.Clear(); e.Handled = true; return; }
            if (!gallery.IsKeyboardFocusWithin || selected == null || Keyboard.Modifiers != ModifierKeys.None) return;
            var focus = Keyboard.FocusedElement as FrameworkElement;
            var focusedEntry = focus == null ? null : focus.DataContext as BrushEntry;
            int index = visible.IndexOf(focusedEntry ?? selected);
            if (e.Key == Key.Left) index--;
            else if (e.Key == Key.Right) index++;
            else if (e.Key == Key.Up) index -= columns;
            else if (e.Key == Key.Down) index += columns;
            else if (e.Key == Key.Home) index = 0;
            else if (e.Key == Key.End) index = visible.Count - 1;
            else return;
            Select(visible[Math.Max(0, Math.Min(visible.Count - 1, index))], true);
            FocusSelectedTile();
            e.Handled = true;
        }

        private void FocusSelectedTile()
        {
            gallery.UpdateLayout();
            int index = visible.IndexOf(selected);
            var row = gallery.ItemContainerGenerator.ContainerFromIndex(index / columns) as DependencyObject;
            if (row == null) return;
            var queue = new Queue<DependencyObject>();
            queue.Enqueue(row);
            while (queue.Count > 0)
            {
                var node = queue.Dequeue();
                var button = node as Button;
                if (button != null && button.DataContext == selected) { button.Focus(); return; }
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++) queue.Enqueue(VisualTreeHelper.GetChild(node, i));
            }
        }
    }
}
