using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace BrushViewer
{
    public sealed class DetailWindow : Window
    {
        private const int TileSize = 256;
        private readonly BrushTip tip;
        private readonly ScrollViewer scroll = new ScrollViewer();
        private readonly Canvas stage = new Canvas();
        private readonly Rectangle paper = new Rectangle();
        private readonly Image fitImage = new Image { Stretch = Stretch.Fill };
        private readonly Dictionary<long, Image> tiles = new Dictionary<long, Image>();
        private readonly BitmapPalette alphaPalette;
        private double zoom, scaleX, scaleY, originX, originY;

        public static void Show(Window owner, BrushTip tip)
        {
            if (tip == null) throw new ArgumentNullException("tip");
            new DetailWindow(owner, tip).ShowDialog();
        }

        private DetailWindow(Window owner, BrushTip tip)
        {
            this.tip = tip;
            Owner = owner;
            Title = "Pinselspitze · Brush Viewer";
            if (owner != null) Icon = owner.Icon;
            WindowStartupLocation = owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
            Width = Math.Min(1040, SystemParameters.WorkArea.Width);
            Height = Math.Min(740, SystemParameters.WorkArea.Height);
            MinWidth = 540;
            MinHeight = 320;
            Background = new SolidColorBrush(Color.FromRgb(33, 38, 34));
            Foreground = new SolidColorBrush(Color.FromRgb(239, 242, 235));
            FontFamily = owner == null ? new FontFamily("Segoe UI") : owner.FontFamily;
            UseLayoutRounding = true;

            if (tip.Bgra == null)
            {
                var colors = new List<Color>(256);
                for (int i = 0; i < 256; i++) colors.Add(Color.FromArgb((byte)i, 0, 0, 0));
                alphaPalette = new BitmapPalette(colors);
            }

            DockPanel body = new DockPanel();
            Content = body;
            Grid bar = new Grid { Margin = new Thickness(18, 12, 16, 12) };
            bar.ColumnDefinitions.Add(new ColumnDefinition());
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            DockPanel.SetDock(bar, Dock.Top);
            body.Children.Add(bar);
            StackPanel heading = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0) };
            heading.Children.Add(new TextBlock { Text = tip.Name, FontSize = 18, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = tip.Name });
            heading.Children.Add(new TextBlock { Text = tip.Width + " × " + tip.Height + " px", Foreground = new SolidColorBrush(Color.FromRgb(179, 187, 178)), FontSize = 12 });
            bar.Children.Add(heading);

            StackPanel choices = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(choices, 1);
            bar.Children.Add(choices);
            Style chip = owner == null ? null : owner.TryFindResource("Chip") as Style;
            AddZoom(choices, chip, "Einpassen", 0);
            AddZoom(choices, chip, "50 %", 0.5);
            AddZoom(choices, chip, "100 %", 1);
            AddZoom(choices, chip, "200 %", 2);

            scroll.Background = new SolidColorBrush(Color.FromRgb(24, 27, 25));
            scroll.CanContentScroll = false;
            scroll.PanningMode = PanningMode.Both;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Content = stage;
            body.Children.Add(scroll);
            paper.Fill = owner == null ? null : owner.TryFindResource("Checker") as Brush;
            if (paper.Fill == null) paper.Fill = Checker();
            stage.Children.Add(paper);
            stage.Children.Add(fitImage);
            RenderOptions.SetBitmapScalingMode(fitImage, BitmapScalingMode.HighQuality);

            Loaded += delegate { Refresh(); };
            LocationChanged += delegate { Refresh(); };
            scroll.ScrollChanged += delegate { Refresh(); };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { e.Handled = true; Close(); }
            };
        }

        private void AddZoom(Panel choices, Style chip, string text, double value)
        {
            RadioButton button = new RadioButton { Content = text, GroupName = "Zoom", MinWidth = value == 0 ? 80 : 55, Margin = new Thickness(2, 0, 0, 0), IsChecked = value == 0 };
            if (chip != null) button.Style = chip;
            else button.Foreground = new SolidColorBrush(Color.FromRgb(208, 235, 149));
            button.Checked += delegate { ChangeZoom(value); };
            choices.Children.Add(button);
        }

        private void ChangeZoom(double value)
        {
            double centerX = scaleX > 0 ? (scroll.HorizontalOffset + scroll.ViewportWidth / 2 - originX) / scaleX : tip.Width / 2.0;
            double centerY = scaleY > 0 ? (scroll.VerticalOffset + scroll.ViewportHeight / 2 - originY) / scaleY : tip.Height / 2.0;
            zoom = value;
            scroll.HorizontalScrollBarVisibility = scroll.VerticalScrollBarVisibility = value == 0 ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
            Refresh();
            scroll.UpdateLayout();
            scroll.ScrollToHorizontalOffset(originX + centerX * scaleX - scroll.ViewportWidth / 2);
            scroll.ScrollToVerticalOffset(originY + centerY * scaleY - scroll.ViewportHeight / 2);
        }

        private void Refresh()
        {
            double viewWidth = scroll.ViewportWidth, viewHeight = scroll.ViewportHeight;
            if (!IsLoaded || viewWidth <= 0 || viewHeight <= 0) return;
            PresentationSource source = PresentationSource.FromVisual(this);
            Matrix dpi = source == null || source.CompositionTarget == null ? Matrix.Identity : source.CompositionTarget.TransformToDevice;
            double physicalZoom = zoom == 0 ? Math.Min(Math.Max(1, viewWidth - 32) * dpi.M11 / tip.Width,
                Math.Max(1, viewHeight - 32) * dpi.M22 / tip.Height) : zoom;
            scaleX = physicalZoom / dpi.M11;
            scaleY = physicalZoom / dpi.M22;
            double w = tip.Width * scaleX, h = tip.Height * scaleY;
            stage.Width = Math.Max(viewWidth, w);
            stage.Height = Math.Max(viewHeight, h);
            originX = Math.Round((stage.Width - w) * 0.5 * dpi.M11) / dpi.M11;
            originY = Math.Round((stage.Height - h) * 0.5 * dpi.M22) / dpi.M22;
            Place(paper, originX, originY, w, h);
            fitImage.Visibility = zoom == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (zoom == 0)
            {
                foreach (Image tile in tiles.Values) stage.Children.Remove(tile);
                tiles.Clear();
                if (fitImage.Source == null) fitImage.Source = BrushImages.Render(tip, 1536, Colors.Black);
                Place(fitImage, originX, originY, w, h);
            }
            else RefreshTiles(viewWidth, viewHeight);
        }

        private void RefreshTiles(double viewWidth, double viewHeight)
        {
            int firstX = Math.Max(0, (int)Math.Floor((scroll.HorizontalOffset - originX) / (TileSize * scaleX)));
            int firstY = Math.Max(0, (int)Math.Floor((scroll.VerticalOffset - originY) / (TileSize * scaleY)));
            int endX = Math.Min((tip.Width - 1) / TileSize + 1, (int)Math.Ceiling((scroll.HorizontalOffset + viewWidth - originX) / (TileSize * scaleX)));
            int endY = Math.Min((tip.Height - 1) / TileSize + 1, (int)Math.Ceiling((scroll.VerticalOffset + viewHeight - originY) / (TileSize * scaleY)));
            List<long> expired = new List<long>();
            foreach (var entry in tiles)
            {
                int x = (int)entry.Key, y = (int)(entry.Key >> 32);
                if (x < firstX || x >= endX || y < firstY || y >= endY) expired.Add(entry.Key);
            }
            foreach (long key in expired) { stage.Children.Remove(tiles[key]); tiles.Remove(key); }

            for (int y = firstY; y < endY; y++)
            for (int x = firstX; x < endX; x++)
            {
                long key = ((long)y << 32) | (uint)x;
                Image tile;
                if (!tiles.TryGetValue(key, out tile))
                {
                    tile = new Image { Stretch = Stretch.Fill, Source = ReadTile(x * TileSize, y * TileSize) };
                    tiles.Add(key, tile);
                    stage.Children.Add(tile);
                }
                RenderOptions.SetBitmapScalingMode(tile, zoom < 1 ? BitmapScalingMode.HighQuality : BitmapScalingMode.NearestNeighbor);
                BitmapSource bitmap = (BitmapSource)tile.Source;
                Place(tile, originX + x * TileSize * scaleX, originY + y * TileSize * scaleY, bitmap.PixelWidth * scaleX, bitmap.PixelHeight * scaleY);
            }
        }

        private BitmapSource ReadTile(int left, int top)
        {
            int width = Math.Min(TileSize, tip.Width - left), height = Math.Min(TileSize, tip.Height - top);
            // Mask brushes keep their compact indexed tiles, color stamps retain all four channels.
            int channels = tip.Bgra == null ? 1 : 4;
            PixelFormat format = tip.Bgra == null ? PixelFormats.Indexed8 : PixelFormats.Bgra32;
            int stride = width * channels;
            byte[] source = tip.Bgra ?? tip.Alpha;
            byte[] pixels = new byte[stride * height];
            for (int y = 0; y < height; y++)
                Buffer.BlockCopy(source, ((top + y) * tip.Width + left) * channels, pixels, y * stride, stride);
            BitmapSource tile = BitmapSource.Create(width, height, 96, 96, format, alphaPalette, pixels, stride);
            tile.Freeze();
            return tile;
        }

        private static void Place(FrameworkElement element, double x, double y, double width, double height)
        {
            Canvas.SetLeft(element, x);
            Canvas.SetTop(element, y);
            element.Width = width;
            element.Height = height;
        }

        private static Brush Checker()
        {
            DrawingGroup pattern = new DrawingGroup();
            using (DrawingContext dc = pattern.Open())
            {
                Brush light = new SolidColorBrush(Color.FromRgb(240, 240, 233));
                Brush shade = new SolidColorBrush(Color.FromRgb(226, 228, 218));
                dc.DrawRectangle(light, null, new Rect(0, 0, 20, 20));
                dc.DrawRectangle(shade, null, new Rect(0, 0, 10, 10));
                dc.DrawRectangle(shade, null, new Rect(10, 10, 10, 10));
            }
            DrawingBrush brush = new DrawingBrush(pattern) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 20, 20) };
            brush.Freeze();
            return brush;
        }
    }
}
