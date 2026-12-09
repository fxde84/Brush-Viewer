using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace BrushViewer
{
    internal static class AtelierTheme
    {
        internal static readonly string PreferencePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Program.AppName, "appearance.txt");

        private static readonly string[,] Palette =
        {
            // Resource, light Atelier, dark Atelier
            { "Canvas",       "#F9F5ED", "#211C19" },
            { "Panel",        "#F2EBE0", "#2A2320" },
            { "WindowBar",    "#FCF8F0", "#251E1B" },
            { "Card",         "#FEFBF5", "#312824" },
            { "Ink",          "#29241F", "#FAEFE5" },
            { "Muted",        "#6B5C4D", "#CBB8AA" },
            { "Line",         "#D7CDBE", "#59473E" },
            { "Hover",        "#F3E9DD", "#3B2E28" },
            { "Pressed",      "#EDE0D0", "#45342C" },
            { "Accent",       "#8E3D30", "#F0A48D" },
            { "AccentHover",  "#773024", "#F7B49F" },
            { "OnAccent",     "#FFFAF3", "#321B14" },
            { "Selected",     "#F7E6DB", "#452E27" },
            { "Paper",        "#EEE7D9", "#DED0C3" },
            { "PaperShade",   "#E4DCCD", "#D0BEB0" },
            { "MarkLine",     "#826E5D", "#826E5D" },
            { "MarkFill",     "#FEFBF5", "#FEF6ED" },
            { "WarningInk",   "#775022", "#F4D6A9" },
            { "WarningFill",  "#F4E7CD", "#3E3022" },
            { "CloseHover",   "#A73530", "#A73530" },
            { "CloseInk",     "#FFFFFF", "#FFFFFF" }
        };

        internal static void Apply(Window window, bool dark)
        {
            var resources = new ResourceDictionary();
            for (int i = 0; i < Palette.GetLength(0); i++)
            {
                var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Palette[i, dark ? 2 : 1]));
                brush.Freeze();
                resources.Add(Palette[i, 0], brush);
            }
            resources.Add("Checker", Checker((Brush)resources["Paper"], (Brush)resources["PaperShade"]));
            resources.Add("AtelierIsDark", dark);

            var merged = window.Resources.MergedDictionaries;
            if (merged.Count == 0) merged.Add(resources);
            else merged[0] = resources;
        }

        private static Brush Checker(Brush light, Brush shade)
        {
            var pattern = new DrawingGroup();
            using (DrawingContext drawing = pattern.Open())
            {
                drawing.DrawRectangle(light, null, new Rect(0, 0, 18, 18));
                drawing.DrawRectangle(shade, null, new Rect(0, 0, 9, 9));
                drawing.DrawRectangle(shade, null, new Rect(9, 9, 9, 9));
            }
            var brush = new DrawingBrush(pattern)
            {
                TileMode = TileMode.Tile,
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, 18, 18),
                ViewportUnits = BrushMappingMode.Absolute,
                Viewport = new Rect(0, 0, 18, 18)
            };
            brush.Freeze();
            return brush;
        }

        internal static bool ReadDarkPreference(string path)
        {
            try { return File.ReadAllText(path).Trim() == "dark"; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        internal static void SavePreference(string path, bool dark)
        {
            string staging = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(staging, dark ? "dark" : "light");
                if (File.Exists(path)) File.Replace(staging, path, null);
                else File.Move(staging, path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            finally
            {
                try { File.Delete(staging); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        internal static void UpdateNativeTitleBar(Window window)
        {
            IntPtr handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) return;
            int enabled = Equals(window.TryFindResource("AtelierIsDark"), true) ? 1 : 0;
            if (DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int)) != 0)
                DwmSetWindowAttribute(handle, 19, ref enabled, sizeof(int));
        }
    }
}
