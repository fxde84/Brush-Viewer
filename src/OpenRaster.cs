using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Linq;

namespace BrushViewer
{
    internal static class OpenRaster
    {
        internal static void Write(Stream output, string name, BrushTip[] tips, int edge, int width, int height,
            CancellationToken cancellation, IProgress<int> progress)
        {
            if ((long)width * height > BrushScaling.MaxPixels)
                throw new InvalidDataException(AppText.Get("TargetPixelLimit"));
            var merged = new BrushTip { Width = width, Height = height, Bgra = new byte[width * height * 4] };
            var layers = new XElement[tips.Length];
            using (var zip = new StoredZip(output))
            using (var buffer = new MemoryStream())
            {
                var mime = Encoding.ASCII.GetBytes("image/openraster");
                zip.Add("mimetype", mime, mime.Length);
                // ORA lists the top layer first. Render from bottom to top for the merged image.
                for (int i = tips.Length - 1; i >= 0; i--)
                {
                    cancellation.ThrowIfCancellationRequested();
                    var tip = BrushScaling.Resize(tips[i], edge, cancellation);
                    var bounds = BrushPng.FindBounds(tip.Bgra ?? tip.Alpha, tip.Width, tip.Height, tip.Bgra == null ? 1 : 4);
                    if (bounds.IsEmpty) bounds = new Int32Rect(0, 0, 1, 1);
                    int x = (width - tip.Width) / 2 + bounds.X, y = (height - tip.Height) / 2 + bounds.Y;
                    var pixels = Crop(tip, bounds);
                    string path = "data/layer" + (i + 1).ToString("D5", CultureInfo.InvariantCulture) + ".png";
                    var layer = new BrushTip { Width = bounds.Width, Height = bounds.Height, Bgra = pixels };
                    WritePng(zip, path, BrushImages.Render(layer, 0, Colors.Black), buffer);
                    Composite(merged, layer, x, y, cancellation);
                    layers[i] = new XElement("layer", new XAttribute("name", XmlName(tip.Name)), new XAttribute("src", path),
                        new XAttribute("x", x), new XAttribute("y", y), new XAttribute("composite-op", "svg:src-over"));
                    if (progress != null) progress.Report(tips.Length - i);
                }
                cancellation.ThrowIfCancellationRequested();
                var image = new XElement("image", new XAttribute("version", "0.0.3"), new XAttribute("name", XmlName(name)),
                    new XAttribute("w", width), new XAttribute("h", height), new XElement("stack", layers));
                buffer.SetLength(0);
                image.Save(buffer);
                zip.Add("stack.xml", buffer.GetBuffer(), checked((int)buffer.Length));
                WritePng(zip, "mergedimage.png", BrushImages.Render(merged, 0, Colors.Black), buffer);
                cancellation.ThrowIfCancellationRequested();
                WritePng(zip, "Thumbnails/thumbnail.png", BrushImages.Render(merged, 256, Colors.Black), buffer);
                zip.Finish();
            }
        }

        private static string XmlName(string name)
        {
            var value = new StringBuilder();
            name = name ?? "";
            for (int i = 0; i < name.Length; i++)
            {
                if (Char.IsSurrogatePair(name, i)) { value.Append(name, i++, 2); continue; }
                value.Append(XmlConvert.IsXmlChar(name[i]) ? name[i] : '\uFFFD');
            }
            return value.ToString();
        }

        private static byte[] Crop(BrushTip tip, Int32Rect bounds)
        {
            if (tip.Bgra != null && bounds.Width == tip.Width && bounds.Height == tip.Height) return tip.Bgra;
            var pixels = new byte[bounds.Width * bounds.Height * 4];
            for (int y = 0; y < bounds.Height; y++)
            {
                int source = (bounds.Y + y) * tip.Width + bounds.X, dest = y * bounds.Width;
                if (tip.Bgra != null) Buffer.BlockCopy(tip.Bgra, source * 4, pixels, dest * 4, bounds.Width * 4);
                else for (int x = 0; x < bounds.Width; x++) pixels[(dest + x) * 4 + 3] = tip.Alpha[source + x];
            }
            return pixels;
        }

        private static void Composite(BrushTip canvas, BrushTip layer, int left, int top, CancellationToken cancellation)
        {
            byte[] dst = canvas.Bgra, src = layer.Bgra;
            for (int y = 0; y < layer.Height; y++)
            {
                cancellation.ThrowIfCancellationRequested();
                int d = ((top + y) * canvas.Width + left) * 4, s = y * layer.Width * 4;
                for (int x = 0; x < layer.Width; x++, d += 4, s += 4)
                {
                    int alpha = src[s + 3];
                    if (alpha == 0) continue;
                    int back = (255 - alpha) * dst[d + 3], total = alpha * 255 + back;
                    for (int c = 0; c < 3; c++)
                        dst[d + c] = (byte)((src[s + c] * alpha * 255 + dst[d + c] * back + total / 2) / total);
                    dst[d + 3] = (byte)((total + 127) / 255);
                }
            }
        }

        private static void WritePng(StoredZip zip, string path, BitmapSource image, MemoryStream buffer)
        {
            buffer.SetLength(0);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            encoder.Save(buffer);
            zip.Add(path, buffer.GetBuffer(), checked((int)buffer.Length));
        }
    }
}
