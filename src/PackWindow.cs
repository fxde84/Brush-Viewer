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

        private static readonly FormatChoice[] Choices =
        {
            Zip("PNG", BrushImageFormat.Png, "Einzelbilder mit Transparenz"),
            Zip("WebP", BrushImageFormat.WebP, "Verlustfreie Einzelbilder mit Transparenz"),
            Zip("TIFF", BrushImageFormat.Tiff, "Einzelbilder mit Transparenz"),
            Zip("JPEG", BrushImageFormat.Jpeg, "Einzelbilder auf weißem Hintergrund"),
            Zip("BMP", BrushImageFormat.Bmp, "Einzelbilder auf weißem Hintergrund"),
            Zip("GBR", BrushImageFormat.Gbr, "Einzelne wiederverwendbare GIMP-Pinsel"),
            new FormatChoice("ABR · Photoshop-Masken", ".abr", "ABR v2 für Rastermasken", PackFormat.Abr, BrushImageFormat.Png),
            new FormatChoice("GIH · GIMP-Pinselgruppe", ".gih", "Spitzen werden beim Zeichnen nacheinander verwendet", PackFormat.Gih, BrushImageFormat.Gbr)
        };

        private static FormatChoice Zip(string name, BrushImageFormat format, string note)
        {
            return new FormatChoice("ZIP mit " + name, ".zip", note, PackFormat.Zip, format);
        }

        private readonly BrushPack pack;
        private readonly Window window;
        private readonly ListBox list;
        private readonly TextBox name;
        private readonly ExportResolution resolution;
        private readonly MenuItem[] options;
        private CancellationTokenSource writing;
        private bool closeRequested;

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
            window.Resources.MergedDictionaries.Add(owner.Resources);
            window.Width = Math.Min(window.Width, SystemParameters.WorkArea.Width);
            window.Height = Math.Min(window.Height, SystemParameters.WorkArea.Height);
            window.SourceInitialized += delegate { AtelierTheme.UpdateNativeTitleBar(window); };

            list = Get<ListBox>("PackItems");
            list.ItemsSource = pack.Items;
            name = Get<TextBox>("PackName");
            name.Text = pack.Name;
            name.TextChanged += delegate { pack.Name = name.Text; };
            resolution = new ExportResolution(window, pack.Resolution, delegate
            {
                pack.Resolution = resolution.Text;
                UpdateControls();
            });
            options = BuildFormatMenu();

            list.SelectionChanged += delegate { UpdateRemoveButton(); };
            list.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key != Key.Delete || writing != null) return;
                RemoveSelected();
                e.Handled = true;
            };
            window.Closed += delegate { list.ItemsSource = null; };
            Get<Button>("PackRemoveButton").Click += delegate { RemoveSelected(); };
            Get<Button>("PackExportButton").Click += delegate { Save(); };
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
            var items = new MenuItem[Choices.Length];
            for (int i = 0; i < items.Length; i++)
            {
                int index = i;
                var item = new MenuItem { Header = Choices[i].Label, IsCheckable = true };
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
            Get<TextBlock>("PackCount").Text = count + (count == 1 ? " Pinselspitze" : " Pinselspitzen");
            Get<TextBlock>("EmptyPack").Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
            var choice = Choices[pack.FormatIndex];
            for (int i = 0; i < options.Length; i++) options[i].IsChecked = i == pack.FormatIndex;
            Get<TextBlock>("PackFormatLabel").Text = choice.Label;
            bool validFormat = choice.Format != PackFormat.Abr || pack.Items.All(item => item.Tip.Bgra == null &&
                item.Tip.Spacing > 0 && item.Tip.Spacing <= UInt16.MaxValue);
            Get<TextBlock>("PackFormatNote").Text = validFormat ? choice.Note : "ABR v2 benötigt Maskenpinsel mit gültigem Spitzenabstand. Farbspitzen lassen sich als GIH oder ZIP speichern.";
            bool validResolution = resolution.UpdateNote(count == 1 ? pack.Items[0].Tip : null);
            Get<Button>("PackExportButton").IsEnabled = count > 0 && !busy && validFormat && validResolution;
            name.IsEnabled = Get<Button>("PackFormatButton").IsEnabled = Get<TextBox>("ResolutionInput").IsEnabled =
                Get<Button>("ResolutionPresets").IsEnabled = !busy;
            Get<Button>("PackCloseButton").Content = busy ? "Export abbrechen" : "Schließen";
            UpdateRemoveButton();
        }

        private void UpdateRemoveButton()
        {
            Get<Button>("PackRemoveButton").IsEnabled = writing == null && list.SelectedItems.Count > 0;
        }

        private void RemoveSelected()
        {
            foreach (var item in list.SelectedItems.Cast<PackItem>().ToArray()) pack.Remove(item);
            Get<TextBlock>("PackStatus").Text = "";
            UpdateControls();
        }

        private async void Save()
        {
            int edge;
            if (writing != null || pack.Items.Count == 0 || !resolution.TryGetEdge(out edge)) return;
            var choice = Choices[pack.FormatIndex];
            var tips = pack.Items.Select(item => item.Tip).ToArray();
            string title = String.IsNullOrWhiteSpace(pack.Name) ? "Mein Brush Pack" : pack.Name.Trim();
            var dialog = new SaveFileDialog
            {
                Title = "Brush Pack speichern", FileName = BrushImages.SafeName(title) + choice.Extension,
                DefaultExt = choice.Extension, Filter = choice.Label + "|*" + choice.Extension, AddExtension = true, OverwritePrompt = true
            };
            bool overwrite = false;
            dialog.FileOk += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                if (String.Equals(Path.GetExtension(dialog.FileName), choice.Extension, StringComparison.OrdinalIgnoreCase))
                    overwrite = File.Exists(dialog.FileName);
                else
                {
                    e.Cancel = true;
                    MessageBox.Show(window, "Verwende die Dateiendung " + choice.Extension + " für das gewählte Pack-Format.", "Pack speichern");
                }
            };
            if (dialog.ShowDialog(window) != true) return;
            string destination = dialog.FileName;

            var cancel = writing = new CancellationTokenSource();
            var status = Get<TextBlock>("PackStatus");
            status.Text = "Pack wird gespeichert …";
            status.ToolTip = null;
            IProgress<int> progress = new Progress<int>(count =>
            {
                if (writing == cancel) status.Text = count + " von " + tips.Length + " Spitzen verarbeitet";
            });
            UpdateControls();
            try
            {
                await Task.Run(() => BrushPackFiles.Save(tips, title, destination, choice.Format, choice.ImageFormat,
                    edge, overwrite, cancel.Token, progress));
                status.Text = "Gespeichert · " + Path.GetFileName(destination);
                status.ToolTip = destination;
            }
            catch (OperationCanceledException) { status.Text = "Pack-Export abgebrochen."; }
            catch (Exception ex)
            {
                status.Text = "Pack konnte nicht gespeichert werden.";
                if (!closeRequested) MessageBox.Show(window, ex.Message, "Pack-Export", MessageBoxButton.OK, MessageBoxImage.Warning);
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
