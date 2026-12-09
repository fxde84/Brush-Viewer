using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace BrushViewer
{
    internal sealed class ExportResolution
    {
        private readonly TextBox input;
        private readonly TextBlock hint, note;

        internal ExportResolution(Window window, string initial, Action changed)
        {
            input = (TextBox)window.FindName("ResolutionInput");
            hint = (TextBlock)window.FindName("ResolutionHint");
            note = (TextBlock)window.FindName("ResolutionNote");
            input.Text = initial;
            SetHint();
            input.TextChanged += delegate { SetHint(); changed(); };

            var menu = Workbench.CreateMenu(window, (Button)window.FindName("ResolutionPresets"));
            foreach (int value in new[] { 0, 256, 512, 1024, 2048, 4096 })
            {
                string text = value == 0 ? "" : value.ToString(CultureInfo.InvariantCulture);
                var item = new MenuItem { Header = value == 0 ? "Originalgröße" : text + " px" };
                item.Click += delegate { input.Text = text; };
                menu.Items.Add(item);
            }
        }

        internal string Text { get { return input.Text; } }

        private void SetHint()
        {
            hint.Visibility = input.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
        }

        internal bool TryGetEdge(out int edge)
        {
            string value = input.Text.Trim();
            edge = 0;
            return value.Length == 0 || (Int32.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out edge) &&
                edge > 0 && edge <= BrushScaling.MaxEdge);
        }

        internal bool UpdateNote(BrushTip tip)
        {
            int edge;
            if (!TryGetEdge(out edge))
            {
                note.Text = "Gib 1 bis 16.384 Pixel ein.";
                return false;
            }
            if (tip == null)
            {
                note.Text = edge == 0 ? "" : "Seitenverhältnis bleibt erhalten.";
                return true;
            }
            try
            {
                int width, height;
                BrushScaling.Dimensions(tip, edge, out width, out height);
                note.Text = "Ausgabe · " + width + " × " + height + " px";
                return true;
            }
            catch (InvalidDataException ex)
            {
                note.Text = ex.Message;
                return false;
            }
        }
    }
}
