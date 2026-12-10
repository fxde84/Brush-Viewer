using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using Microsoft.Win32;

namespace BrushViewer
{
    internal sealed class PackWindow
    {
        private sealed class FormatChoice
        {
            internal readonly string Label, Extension, Note;
            internal readonly PackFormat Format;
            internal readonly BrushImageFormat ImageFormat;

            internal FormatChoice(string label, string extension, string note, PackFormat format, BrushImageFormat imageFormat)
            {
                Label = label;
                Extension = extension;
                Note = note;
                Format = format;
                ImageFormat = imageFormat;
            }
        }

        private readonly FormatChoice[] choices =
        {
            Zip("PNG", BrushImageFormat.Png, AppText.Get("PackImagesTransparent")),
            Zip("WebP", BrushImageFormat.WebP, AppText.Get("PackImagesLossless")),
            Zip("TIFF", BrushImageFormat.Tiff, AppText.Get("PackImagesTransparent")),
            Zip("JPEG", BrushImageFormat.Jpeg, AppText.Get("PackImagesWhite")),
            Zip("BMP", BrushImageFormat.Bmp, AppText.Get("PackImagesWhite")),
            Zip("GBR", BrushImageFormat.Gbr, AppText.Get("PackGimpBrushes")),
            new FormatChoice(AppText.Get("AbrPackLabel"), ".abr", AppText.Get("AbrPackNote"), PackFormat.Abr, BrushImageFormat.Png),
            new FormatChoice(AppText.Get("GihPackLabel"), ".gih", AppText.Get("GihPackNote"), PackFormat.Gih, BrushImageFormat.Gbr),
            new FormatChoice("OpenRaster (.ora)", ".ora", AppText.Get("OraPackNote"), PackFormat.Ora, BrushImageFormat.Png)
        };

        private static FormatChoice Zip(string name, BrushImageFormat format, string note)
        {
            return new FormatChoice(AppText.Get("ZipFormat", name), ".zip", note, PackFormat.Zip, format);
        }

        private readonly BrushPack pack;
        private readonly Window window;
        private readonly ListBox list;
        private readonly TextBox name, itemName;
        private readonly ExportResolution resolution;
        private readonly MenuItem[] options;
        private CancellationTokenSource writing;
        private bool closeRequested, loadingProject;

        internal static void Show(Window owner, BrushPack pack)
        {
            new PackWindow(owner, pack).window.ShowDialog();
        }

        private PackWindow(Window owner, BrushPack pack)
        {
            this.pack = pack;
            using (var stream = typeof(PackWindow).Assembly.GetManifestResourceStream("BrushViewer.PackWindow.xaml"))
                window = (Window)XamlReader.Load(stream);
            window.Owner = owner;
            window.Icon = owner.Icon;
            window.Language = owner.Language;
            window.Resources.MergedDictionaries.Add(owner.Resources);
            window.Width = Math.Min(window.Width, SystemParameters.WorkArea.Width);
            window.Height = Math.Min(window.Height, SystemParameters.WorkArea.Height);
            window.SourceInitialized += delegate { AtelierTheme.UpdateNativeTitleBar(window); };

            list = Get<ListBox>("PackItems");
            list.ItemsSource = pack.Items;
            name = Get<TextBox>("PackName");
            itemName = Get<TextBox>("PackItemName");
            name.Text = pack.Name;
            name.TextChanged += delegate { if (!loadingProject) { pack.Name = name.Text; UpdateControls(); } };
            resolution = new ExportResolution(window, pack.Resolution, delegate
            {
                if (loadingProject) return;
                pack.Resolution = resolution.Text;
                UpdateControls();
            });
            options = BuildFormatMenu();

            list.SelectionChanged += delegate
            {
                itemName.Text = SelectedItem == null ? "" : SelectedItem.Name;
                UpdateItemControls();
            };
            itemName.TextChanged += delegate { UpdateItemControls(); };
            itemName.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key != Key.Enter) return;
                RenameSelected();
                e.Handled = true;
            };
            list.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key != Key.Delete || writing != null) return;
                RemoveSelected();
                e.Handled = true;
            };
            window.Closed += delegate { list.ItemsSource = null; };
            Get<Button>("PackRemoveButton").Click += delegate { RemoveSelected(); };
            Get<Button>("PackMoveUp").Click += delegate { MoveSelected(-1); };
            Get<Button>("PackMoveDown").Click += delegate { MoveSelected(1); };
            Get<Button>("PackRenameButton").Click += delegate { RenameSelected(); };
            Get<Button>("PackExportButton").Click += async delegate { await ExportPack(); };
            Get<Button>("PackSheetButton").Click += async delegate { await ExportSheet(); };
            Get<Button>("PackProjectSave").Click += async delegate { await SaveProject(); };
            Get<Button>("PackProjectOpen").Click += async delegate { await OpenProject(); };
            Get<Button>("PackCloseButton").Click += delegate
            {
                if (writing == null) window.Close();
                else writing.Cancel();
            };
            window.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                if (writing == null) return;
                e.Cancel = true;
                closeRequested = true;
                writing.Cancel();
            };
            UpdateControls();
        }

        private T Get<T>(string id) where T : class { return (T)window.FindName(id); }

        private MenuItem[] BuildFormatMenu()
        {
            var menu = Workbench.CreateMenu(window, Get<Button>("PackFormatButton"));
            var items = new MenuItem[choices.Length];
            for (int i = 0; i < items.Length; i++)
            {
                int index = i;
                var item = new MenuItem { Header = choices[i].Label, IsCheckable = true };
                item.Click += delegate { pack.FormatIndex = index; UpdateControls(); };
                items[i] = item;
                menu.Items.Add(item);
            }
            return items;
        }

        private void UpdateControls()
        {
            int count = pack.Items.Count;
            bool busy = writing != null;
            var countLabel = Get<TextBlock>("PackCount");
            countLabel.Text = AppText.TipCount(count);
            countLabel.ToolTip = pack.ProjectPath;
            if (pack.ProjectPath != null)
                countLabel.Text += " · " + Path.GetFileNameWithoutExtension(pack.ProjectPath) + (pack.IsDirty ? " · " + AppText.Get("PackChanged") : "");
            Get<TextBlock>("EmptyPack").Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
            var choice = choices[pack.FormatIndex];
            for (int i = 0; i < options.Length; i++) options[i].IsChecked = i == pack.FormatIndex;
            Get<TextBlock>("PackFormatLabel").Text = choice.Label;
            bool validFormat = choice.Format != PackFormat.Abr || pack.Items.All(item => item.Tip.Bgra == null &&
                item.Tip.Spacing > 0 && item.Tip.Spacing <= UInt16.MaxValue);
            Get<TextBlock>("PackFormatNote").Text = validFormat ? choice.Note : AppText.Get("AbrPackInvalid");
            bool validResolution = resolution.UpdateNote(count == 1 ? pack.Items[0].Tip : null);
            Get<Button>("PackExportButton").IsEnabled = count > 0 && !busy && validFormat && validResolution;
            Get<Button>("PackSheetButton").IsEnabled = count > 0 && !busy;
            Get<Button>("PackProjectSave").IsEnabled = !busy && (count > 0 || pack.ProjectPath != null);
            Get<Button>("PackProjectOpen").IsEnabled = !busy;
            name.IsEnabled = Get<Button>("PackFormatButton").IsEnabled = Get<TextBox>("ResolutionInput").IsEnabled =
                Get<Button>("ResolutionPresets").IsEnabled = list.IsEnabled = !busy;
            Get<Button>("PackCloseButton").Content = busy ? AppText.Get("Cancel") : AppText.Get("Close");
            UpdateItemControls();
        }

        private PackItem SelectedItem { get { return list.SelectedItems.Count == 1 ? (PackItem)list.SelectedItem : null; } }

        private void UpdateItemControls()
        {
            bool ready = writing == null;
            var item = SelectedItem;
            int index = item == null ? -1 : pack.Items.IndexOf(item);
            Get<Button>("PackRemoveButton").IsEnabled = ready && list.SelectedItems.Count > 0;
            Get<Button>("PackMoveUp").IsEnabled = ready && index > 0;
            Get<Button>("PackMoveDown").IsEnabled = ready && index >= 0 && index < pack.Items.Count - 1;
            itemName.IsEnabled = ready && item != null;
            string title = itemName.Text.Trim();
            Get<Button>("PackRenameButton").IsEnabled = itemName.IsEnabled && title.Length > 0 && title.Length <= 255 && title != item.Name;
        }

        private void RenameSelected()
        {
            if (!Get<Button>("PackRenameButton").IsEnabled) return;
            pack.Rename(SelectedItem, itemName.Text.Trim());
            itemName.Text = SelectedItem.Name;
            UpdateControls();
        }

        private void MoveSelected(int delta)
        {
            var item = SelectedItem;
            if (writing != null || item == null) return;
            pack.Move(item, delta);
            list.SelectedItem = item;
            list.ScrollIntoView(item);
            UpdateControls();
        }

        private void RemoveSelected()
        {
            foreach (var item in list.SelectedItems.Cast<PackItem>().ToArray()) pack.Remove(item);
            Get<TextBlock>("PackStatus").Text = "";
            UpdateControls();
        }

        private string PackTitle { get { return String.IsNullOrWhiteSpace(pack.Name) ? AppText.Get("DefaultPackName") : pack.Name.Trim(); } }

        private string ChooseDestination(string title, string name, string extension, string filter, out bool overwrite)
        {
            var dialog = new SaveFileDialog
            {
                Title = title, FileName = name, DefaultExt = extension, Filter = filter, AddExtension = true, OverwritePrompt = true
            };
            bool replace = false;
            dialog.FileOk += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                if (String.Equals(Path.GetExtension(dialog.FileName), extension, StringComparison.OrdinalIgnoreCase))
                    replace = File.Exists(dialog.FileName);
                else
                {
                    e.Cancel = true;
                    MessageBox.Show(window, AppText.Get("ChooseExtension", extension), title);
                }
            };
            bool accepted = dialog.ShowDialog(window) == true;
            overwrite = replace;
            return accepted ? dialog.FileName : null;
        }

        private async Task ExportPack()
        {
            int edge;
            if (writing != null || pack.Items.Count == 0 || !resolution.TryGetEdge(out edge)) return;
            var choice = choices[pack.FormatIndex];
            var tips = pack.Items.Select(item => item.Tip).ToArray();
            string title = PackTitle;
            bool overwrite;
            string path = ChooseDestination(AppText.Get("ExportPackDialog"), BrushImages.SafeName(title) + choice.Extension,
                choice.Extension, choice.Label + "|*" + choice.Extension, out overwrite);
            if (path == null) return;
            await RunOperation(AppText.Get("PackExportAction"), AppText.Get("PackExporting"), tips.Length, async (cancel, progress) =>
            {
                await Task.Run(() => BrushPackFiles.Save(tips, title, path, choice.Format, choice.ImageFormat, edge, overwrite, cancel, progress));
                return path;
            });
        }

        private async Task ExportSheet()
        {
            if (writing != null || pack.Items.Count == 0) return;
            var tips = pack.Items.Select(item => item.Tip).ToArray();
            string title = PackTitle;
            bool multiple = PackPreviewSheet.Pages(tips.Length) > 1;
            string extension = multiple ? ".zip" : ".png";
            bool overwrite;
            string path = ChooseDestination(AppText.Get("ExportPreviewSheet"), BrushImages.SafeName(title + " - " + AppText.Get("Preview")) + extension,
                extension, multiple ? AppText.Get("SheetZipLabel") + "|*.zip" : AppText.Get("SheetPngLabel") + "|*.png", out overwrite);
            if (path == null) return;
            await RunOperation(AppText.Get("SheetExportAction"), AppText.Get("SheetExporting"), tips.Length, async (cancel, progress) =>
            {
                await Task.Run(() => PackPreviewSheet.Save(tips, title, path, overwrite, cancel, progress));
                return path;
            });
        }

        private async Task SaveProject()
        {
            if (writing != null) return;
            bool overwrite;
            string suggested = pack.ProjectPath ?? BrushImages.SafeName(PackTitle) + PackProject.Extension;
            string path = ChooseDestination(AppText.Get("SavePackProject"), suggested, PackProject.Extension, PackProject.Filter, out overwrite);
            if (path == null) return;
            var project = new PackProject(pack);
            await RunOperation(AppText.Get("SaveProject"), AppText.Get("ProjectSaving"), project.Items.Length, async (cancel, progress) =>
            {
                await Task.Run(() => project.Save(path, overwrite, cancel, progress));
                pack.MarkSaved(path);
                return path;
            });
        }

        private async Task OpenProject()
        {
            if (writing != null) return;
            var dialog = new OpenFileDialog
            {
                Title = AppText.Get("OpenPackProject"), Filter = PackProject.Filter, CheckFileExists = true
            };
            if (dialog.ShowDialog(window) != true) return;
            if (pack.IsDirty && MessageBox.Show(window,
                AppText.Get("ConfirmOpenProject"),
                AppText.Get("OpenPackProject"), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            string path = dialog.FileName;
            await RunOperation(AppText.Get("OpenProject"), AppText.Get("ProjectOpening"), 0, async (cancel, progress) =>
            {
                var project = await Task.Run(() => PackProject.Read(path, cancel));
                cancel.ThrowIfCancellationRequested();
                loadingProject = true;
                try
                {
                    pack.Load(project, path);
                    name.Text = pack.Name;
                    Get<TextBox>("ResolutionInput").Text = pack.Resolution;
                }
                finally { loadingProject = false; }
                return path;
            });
        }

        private async Task RunOperation(string title, string starting, int total,
            Func<CancellationToken, IProgress<int>, Task<string>> work)
        {
            var cancel = writing = new CancellationTokenSource();
            var status = Get<TextBlock>("PackStatus");
            status.Text = starting;
            status.ToolTip = null;
            IProgress<int> progress = new Progress<int>(count =>
            {
                if (writing == cancel) status.Text = AppText.Get("PackProgress", count, total);
            });
            UpdateControls();
            try
            {
                string destination = await work(cancel.Token, progress);
                status.Text = AppText.Get("PackOperationDone", Path.GetFileName(destination));
                status.ToolTip = destination;
            }
            catch (OperationCanceledException) { status.Text = AppText.Get("OperationCanceled"); }
            catch (Exception ex)
            {
                status.Text = AppText.Get("OperationFailed");
                if (!closeRequested) MessageBox.Show(window, ex.GetBaseException().Message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                writing = null;
                cancel.Dispose();
                if (closeRequested) window.Close();
                else UpdateControls();
            }
        }
    }
}
