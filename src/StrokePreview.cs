using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BrushViewer
{
    public static class StrokePreview
    {
        private const int CanvasWidth = 630;
        private const int CanvasHeight = 350;

        public static BitmapSource Render(BrushTip tip)
        {
            // Read a large source mask once. Each dab then samples the same small stamp.
            BitmapSource stamp = BrushImages.Render(tip, 80, Colors.Black);
            int width = stamp.PixelWidth;
            int height = stamp.PixelHeight;
            byte[] pixels = new byte[width * height * 4];
            stamp.CopyPixels(pixels, width * 4, 0);

            byte[] canvas = new byte[CanvasWidth * CanvasHeight * 4];
            double length = CanvasWidth * 0.84;
            for (double distance = 0; distance <= length; )
            {
                double t = distance / length;
                double pressure = Math.Pow(Math.Sin(Math.PI * t), 0.78);
                double size = CanvasHeight * (0.014 + 0.166 * pressure);
                double scale = size / Math.Max(width, height);
                double dabWidth = Math.Max(1, width * scale);
                double dabHeight = Math.Max(1, height * scale);
                double x = CanvasWidth * 0.08 + distance;
                double y = CanvasHeight * (0.56 - 0.12 * t - 0.14 * Math.Sin(2 * Math.PI * t));
                CompositeDab(canvas, pixels, tip.Bgra != null, width, height, x, y, dabWidth, dabHeight, 0.20 + 0.52 * pressure);
                distance += Math.Max(0.9, dabWidth * 0.105);
            }

            BitmapSource image = BitmapSource.Create(CanvasWidth, CanvasHeight, 96, 96, PixelFormats.Bgra32, null, canvas, CanvasWidth * 4);
            image.Freeze();
            return image;
        }

        private static void CompositeDab(byte[] canvas, byte[] pixels, bool color, int width, int height,
            double centerX, double centerY, double dabWidth, double dabHeight, double flow)
        {
            double left = centerX - dabWidth * 0.5;
            double top = centerY - dabHeight * 0.5;
            int firstX = Math.Max(0, (int)Math.Floor(left));
            int firstY = Math.Max(0, (int)Math.Floor(top));
            int lastX = Math.Min(CanvasWidth, (int)Math.Ceiling(left + dabWidth));
            int lastY = Math.Min(CanvasHeight, (int)Math.Ceiling(top + dabHeight));
            for (int y = firstY; y < lastY; y++)
            {
                double sy = Math.Max(0, Math.Min(height - 1, (y + 0.5 - top) * height / dabHeight - 0.5));
                int y0 = (int)sy;
                int y1 = Math.Min(y0 + 1, height - 1);
                double fy = sy - y0;
                double coverageY = Math.Min(y + 1, top + dabHeight) - Math.Max(y, top);
                for (int x = firstX; x < lastX; x++)
                {
                    double sx = Math.Max(0, Math.Min(width - 1, (x + 0.5 - left) * width / dabWidth - 0.5));
                    int x0 = (int)sx;
                    int x1 = Math.Min(x0 + 1, width - 1);
                    double fx = sx - x0;
                    int i00 = (y0 * width + x0) * 4, i01 = (y0 * width + x1) * 4;
                    int i10 = (y1 * width + x0) * 4, i11 = (y1 * width + x1) * 4;
                    // Weight the four source samples by coverage and opacity before mixing their colors.
                    double a00 = (1 - fy) * (1 - fx) * pixels[i00 + 3];
                    double a01 = (1 - fy) * fx * pixels[i01 + 3];
                    double a10 = fy * (1 - fx) * pixels[i10 + 3];
                    double a11 = fy * fx * pixels[i11 + 3];
                    double coverageX = Math.Min(x + 1, left + dabWidth) - Math.Max(x, left);
                    double strength = coverageX * coverageY * flow;
                    double sourceAlpha = (a00 + a01 + a10 + a11) * strength;
                    if (sourceAlpha <= 0) continue;
                    int dest = (y * CanvasWidth + x) * 4;
                    double under = canvas[dest + 3] * (1 - sourceAlpha / 255);
                    double combined = sourceAlpha + under;
                    if (color)
                    {
                        for (int c = 0; c < 3; c++)
                        {
                            double source = a00 * pixels[i00 + c] + a01 * pixels[i01 + c] +
                                            a10 * pixels[i10 + c] + a11 * pixels[i11 + c];
                            canvas[dest + c] = (byte)Math.Round((source * strength + canvas[dest + c] * under) / combined);
                        }
                    }
                    canvas[dest + 3] = (byte)Math.Round(combined);
                }
            }
        }
    }
}
