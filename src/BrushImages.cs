using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BrushViewer
{
    public enum BrushImageFormat { Png, Jpeg, Bmp, Tiff, Gbr, WebP }

    public static class BrushImages
    {
        // The returned image is frozen so the caller may render thumbnails off the UI thread.
        public static BitmapSource Render(BrushTip tip, int maxEdge, Color ink)
        {
            if (tip != null) tip = tip.Snapshot();
            Validate(tip);
            if (maxEdge < 0) throw new ArgumentOutOfRangeException("maxEdge");

            int width = tip.Width;
            int height = tip.Height;
            int longest = Math.Max(width, height);
            if (maxEdge > 0 && longest > maxEdge)
            {
                double scale = (double)maxEdge / longest;
                width = Math.Max(1, (int)Math.Round(width * scale));
                height = Math.Max(1, (int)Math.Round(height * scale));
            }

            int stride = checked(width * 4);
            if (width == tip.Width && height == tip.Height)
            {
                if (tip.Bgra != null) return Bitmap(width, height, PixelFormats.Bgra32, tip.Bgra, stride);
                byte[] full = new byte[checked(stride * height)];
                for (int i = 0; i < tip.Alpha.Length; i++)
                    WritePixel(full, i * 4, tip.Alpha[i], ink);
                return Bitmap(width, height, PixelFormats.Bgra32, full, stride);
            }

            // Average each source area so a fine or isolated mark survives reduction.
            byte[] pixels = new byte[checked(stride * height)];
            int[] xBounds = new int[width + 1];
            for (int x = 0; x <= width; x++)
                xBounds[x] = (int)((long)x * tip.Width / width);

            for (int y = 0; y < height; y++)
            {
                int top = (int)((long)y * tip.Height / height);
                int bottom = (int)((long)(y + 1) * tip.Height / height);
                for (int x = 0; x < width; x++)
                {
                    int left = xBounds[x], right = xBounds[x + 1];
                    int count = (right - left) * (bottom - top);
                    int dest = y * stride + x * 4;
                    if (tip.Bgra != null)
                    {
                        AverageColor(tip, left, top, right, bottom, pixels, dest);
                        continue;
                    }
                    long sum = 0;
                    for (int sy = top; sy < bottom; sy++)
                    {
                        int row = sy * tip.Width;
                        for (int sx = left; sx < right; sx++) sum += tip.Alpha[row + sx];
                    }
                    WritePixel(pixels, dest, (byte)((sum + count / 2) / count), ink);
                }
            }
            return Bitmap(width, height, PixelFormats.Bgra32, pixels, stride);
        }

        private static void AverageColor(BrushTip tip, int left, int top, int right, int bottom, byte[] output, int offset)
        {
            long blue = 0, green = 0, red = 0, alpha = 0;
            byte[] src = tip.Bgra;
            for (int y = top; y < bottom; y++)
            {
                int pos = (y * tip.Width + left) * 4;
                for (int x = left; x < right; x++, pos += 4)
                {
                    int a = src[pos + 3];
                    alpha += a;
                    blue += src[pos] * a;
                    green += src[pos + 1] * a;
                    red += src[pos + 2] * a;
                }
            }
            if (alpha == 0) return;
            int count = (right - left) * (bottom - top);
            output[offset] = (byte)((blue + alpha / 2) / alpha);
            output[offset + 1] = (byte)((green + alpha / 2) / alpha);
            output[offset + 2] = (byte)((red + alpha / 2) / alpha);
            output[offset + 3] = (byte)((alpha + count / 2) / count);
        }

        private static void WritePixel(byte[] pixels, int offset, byte alpha, Color ink)
        {
            pixels[offset] = ink.B;
            pixels[offset + 1] = ink.G;
            pixels[offset + 2] = ink.R;
            pixels[offset + 3] = (byte)((alpha * ink.A + 127) / 255);
        }

        internal static void Validate(BrushTip tip)
        {
            if (tip == null) throw new ArgumentNullException("tip");
            long count = (long)tip.Width * tip.Height;
            byte[] data = tip.Bgra ?? tip.Alpha;
            int channels = tip.Bgra == null ? 1 : 4;
            if (tip.Width <= 0 || tip.Height <= 0 || count > Int32.MaxValue || data == null || data.LongLength != count * channels)
                throw new InvalidDataException(AppText.Get("TipDataSize"));
        }

        private static BitmapSource Bitmap(int width, int height, PixelFormat format, byte[] pixels, int stride)
        {
            BitmapSource image = BitmapSource.Create(width, height, 96, 96, format, null, pixels, stride);
            image.Freeze();
            return image;
        }

        private static BitmapSource WithWhiteBackground(BrushTip tip)
        {
            if (tip != null) tip = tip.Snapshot();
            Validate(tip);
            if (tip.Bgra != null)
            {
                int stride = checked(tip.Width * 3);
                byte[] bgr = new byte[checked(stride * tip.Height)];
                for (int src = 0, dest = 0; src < tip.Bgra.Length; src += 4, dest += 3)
                {
                    int alpha = tip.Bgra[src + 3];
                    for (int channel = 0; channel < 3; channel++)
                        bgr[dest + channel] = (byte)(255 - ((255 - tip.Bgra[src + channel]) * alpha + 127) / 255);
                }
                return Bitmap(tip.Width, tip.Height, PixelFormats.Bgr24, bgr, stride);
            }
            byte[] gray = new byte[tip.Alpha.Length];
            for (int i = 0; i < gray.Length; i++) gray[i] = (byte)(255 - tip.Alpha[i]);
            return Bitmap(tip.Width, tip.Height, PixelFormats.Gray8, gray, tip.Width);
        }

        public static string Extension(BrushImageFormat format)
        {
            switch (format)
            {
                case BrushImageFormat.Png: return ".png";
                case BrushImageFormat.Jpeg: return ".jpg";
                case BrushImageFormat.Bmp: return ".bmp";
                case BrushImageFormat.Tiff: return ".tif";
                case BrushImageFormat.Gbr: return ".gbr";
                case BrushImageFormat.WebP: return ".webp";
                default: throw new ArgumentOutOfRangeException("format");
            }
        }

        public static string SafeName(string name)
        {
            const int limit = 100;
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder result = new StringBuilder();
            foreach (char ch in (name ?? "").Trim())
            {
                if (result.Length == limit) break;
                result.Append(Array.IndexOf(invalid, ch) >= 0 || char.IsControl(ch) ? '_' : ch);
            }
            if (result.Length > 0 && char.IsHighSurrogate(result[result.Length - 1])) result.Length--;
            string value = result.ToString().TrimEnd(' ', '.');
            if (value.Length == 0) return AppText.Get("FallbackBrush");

            string device = value.Split('.')[0].TrimEnd().ToUpperInvariant();
            if (device == "CON" || device == "PRN" || device == "AUX" || device == "NUL" ||
                device == "CONIN$" || device == "CONOUT$" || device == "CLOCK$" ||
                (device.Length == 4 && (device.StartsWith("COM", StringComparison.Ordinal) || device.StartsWith("LPT", StringComparison.Ordinal)) &&
                 "123456789¹²³".IndexOf(device[3]) >= 0))
                return "_" + value;
            return value;
        }

        private static BitmapEncoder Encoder(BrushImageFormat format)
        {
            switch (format)
            {
                case BrushImageFormat.Png: return new PngBitmapEncoder();
                case BrushImageFormat.Jpeg: return new JpegBitmapEncoder { QualityLevel = 95 };
                case BrushImageFormat.Bmp: return new BmpBitmapEncoder();
                case BrushImageFormat.Tiff: return new TiffBitmapEncoder { Compression = TiffCompressOption.Zip };
                default: throw new ArgumentOutOfRangeException("format");
            }
        }

        internal static void WriteImage(BrushTip tip, Stream output, BrushImageFormat format)
        {
            if (format == BrushImageFormat.Gbr) { GimpBrushes.WriteGbr(output, tip); return; }
            if (format == BrushImageFormat.WebP) { LosslessWebP.Write(output, tip); return; }
            BitmapEncoder encoder = Encoder(format);
            BitmapSource source = format == BrushImageFormat.Png || format == BrushImageFormat.Tiff
                ? Render(tip, 0, Colors.Black) : WithWhiteBackground(tip);
            encoder.Frames.Add(BitmapFrame.Create(source));
            encoder.Save(output);
        }

        internal static string WriteTemporary(string directory, Action<Stream> write)
        {
            string path = Path.Combine(directory, ".brush-" + Guid.NewGuid().ToString("N") + ".tmp");
            FileStream stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            try
            {
                using (stream)
                {
                    write(stream);
                    stream.Flush(true);
                }
            }
            catch { File.Delete(path); throw; }
            return path;
        }

        public static void Save(BrushTip tip, string path, BrushImageFormat format, bool overwrite)
        {
            SaveOutput(path, overwrite, stream => WriteImage(tip, stream, format));
        }

        internal static void SaveOutput(string path, bool overwrite, Action<Stream> write)
        {
            string target = Path.GetFullPath(path);
            string temporary = WriteTemporary(Path.GetDirectoryName(target), write);
            try
            {
                if (overwrite && File.Exists(target)) File.Replace(temporary, target, null, true);
                else File.Move(temporary, target);
            }
            finally { File.Delete(temporary); }
        }

        public static string SaveUnique(BrushTip tip, string directory, BrushImageFormat format)
        {
            if (tip == null) throw new ArgumentNullException("tip");
            return SaveUnique(tip, directory, format, tip.Name);
        }

        public static string SaveUnique(BrushTip tip, string directory, BrushImageFormat format, string fileStem)
        {
            string folder = Path.GetFullPath(directory);
            string extension = Extension(format);
            string temporary = WriteTemporary(folder, stream => WriteImage(tip, stream, format));
            try
            {
                string basename = SafeName(fileStem);
                for (int index = 1; ; index++)
                {
                    string suffix = index == 1 ? "" : " (" + index.ToString(CultureInfo.InvariantCulture) + ")";
                    string target = Path.Combine(folder, basename + suffix + extension);
                    if (File.Exists(target) || Directory.Exists(target)) continue;
                    try { File.Move(temporary, target); return target; }
                    catch (IOException ex)
                    {
                        // Another export may have claimed this filename between the check and the move.
                        int error = ex.HResult & 0xFFFF;
                        if (error != 80 && error != 183) throw;
                    }
                }
            }
            finally { File.Delete(temporary); }
        }
    }
}
