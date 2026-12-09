using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace BrushViewer
{
    internal sealed class PngImportWindow
    {
        internal readonly PngMode Mode;
        internal readonly bool Trim;

        private PngImportWindow(PngMode mode, bool trim) { Mode = mode; Trim = trim; }

        internal static PngImportWindow Choose(Window owner, BrushTip sample, int count)
        {
            Window window;
            using (var stream = typeof(PngImportWindow).Assembly.GetManifestResourceStream("BrushViewer.PngImportWindow.xaml"))
                window = (Window)XamlReader.Load(stream);
            window.Owner = owner;
            window.Icon = owner.Icon;
            window.Language = owner.Language;
            window.Width = Math.Min(window.Width, SystemParameters.WorkArea.Width);
            window.Resources.MergedDictionaries.Add(owner.Resources);
            window.SourceInitialized += delegate { AtelierTheme.UpdateNativeTitleBar(window); };
            var alpha = (RadioButton)window.FindName("PngAlpha");
            var luminance = (RadioButton)window.FindName("PngLuminance");
            var trim = (CheckBox)window.FindName("PngTrim");
            var image = (Image)window.FindName("PngPreview");
            var summary = (TextBlock)window.FindName("PngSummary");
            summary.Text = count == 1 ? sample.Name : AppText.Get("PngPreviewSummary", count, sample.Name);
            Func<PngMode> mode = () => alpha.IsChecked == true ? PngMode.Alpha :
                luminance.IsChecked == true ? PngMode.Luminance : PngMode.Color;
            RoutedEventHandler preview = delegate
            {
                image.Source = BrushImages.Render(BrushPng.Convert(sample, mode(), trim.IsChecked == true), 0, Colors.Black);
            };
            window.AddHandler(RadioButton.CheckedEvent, preview);
            trim.Checked += preview;
            trim.Unchecked += preview;
            preview(null, null);
            ((Button)window.FindName("PngAccept")).Click += delegate { window.DialogResult = true; };
            return window.ShowDialog() == true ? new PngImportWindow(mode(), trim.IsChecked == true) : null;
        }
    }
}
