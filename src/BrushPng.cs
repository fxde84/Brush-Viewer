using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BrushViewer
{
    internal enum PngMode { Color, Alpha, Luminance }

    internal static class BrushPng
    {
        internal static BrushLibrary Read(string path)
        {
            using (var stream = File.OpenRead(path))
            {
                var library = new BrushLibrary();
                library.Brushes.Add(ReadTip(stream, Path.GetFileNameWithoutExtension(path), BrushPack.MaxBytes));
                return library;
            }
        }

        internal static BrushTip ReadTip(Stream stream, string name, long remainingBytes, bool preserveSamples = false)
        {
            var options = BitmapCreateOptions.PreservePixelFormat;
            if (preserveSamples) options |= BitmapCreateOptions.IgnoreColorProfile;
            var decoder = new PngBitmapDecoder(stream, options, BitmapCacheOption.OnDemand);
            var frame = decoder.Frames[0];
            int width = frame.PixelWidth, height = frame.PixelHeight;
            if (width < 1 || height < 1 || width > BrushScaling.MaxEdge || height > BrushScaling.MaxEdge ||
                (long)width * height > BrushScaling.MaxPixels)
                throw new InvalidDataException(AppText.Get("PngSizeLimit"));

            if ((long)width * height * 4 > remainingBytes)
                throw new InvalidDataException(AppText.Get("LibraryCapacity"));
            BitmapSource image = frame.Format == PixelFormats.Bgra32 ? (BitmapSource)frame :
                new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
            var data = new byte[width * height * 4];
            image.CopyPixels(data, width * 4, 0);
            return new BrushTip { Name = name, Width = width, Height = height, Bgra = data };
        }

        internal static BrushTip PreviewSource(BrushTip tip)
        {
            var image = BrushImages.Render(tip, 440, Colors.Black);
            int width = image.PixelWidth, height = image.PixelHeight;
            var data = new byte[width * height * 4];
            image.CopyPixels(data, width * 4, 0);
            return new BrushTip { Name = tip.Name, Width = width, Height = height, Bgra = data };
        }

        internal static BrushTip Convert(BrushTip source, PngMode mode, bool trim)
        {
            bool color = mode == PngMode.Color;
            if (color && !trim) return source;
            int width = source.Width, height = source.Height;
            int channels = color ? 4 : 1;
            byte[] data = color ? source.Bgra : CreateMask(source.Bgra, mode);
            var bounds = trim ? FindBounds(data, width, height, channels) : Int32Rect.Empty;
            if (bounds.IsEmpty) bounds = new Int32Rect(0, 0, width, height);
            if (bounds.Width != width || bounds.Height != height)
            {
                var cropped = new byte[bounds.Width * bounds.Height * channels];
                int stride = bounds.Width * channels;
                for (int y = 0; y < bounds.Height; y++)
                    Buffer.BlockCopy(data, ((bounds.Y + y) * width + bounds.X) * channels, cropped, y * stride, stride);
                data = cropped;
            }
            return new BrushTip
            {
                Name = source.Name, Spacing = source.Spacing, Width = bounds.Width, Height = bounds.Height,
                Alpha = color ? null : data, Bgra = color ? data : null
            };
        }

        private static byte[] CreateMask(byte[] pixels, PngMode mode)
        {
            var mask = new byte[pixels.Length / 4];
            for (int i = 0, pos = 0; i < mask.Length; i++, pos += 4)
            {
                int alpha = pixels[pos + 3];
                if (mode == PngMode.Luminance)
                {
                    // Apply the alpha to the inverse luminance. White and clear areas do not paint.
                    int luminance = (722 * pixels[pos] + 7152 * pixels[pos + 1] + 2126 * pixels[pos + 2] + 5000) / 10000;
                    alpha = (alpha * (255 - luminance) + 127) / 255;
                }
                mask[i] = (byte)alpha;
            }
            return mask;
        }

        internal static Int32Rect FindBounds(byte[] data, int width, int height, int channels)
        {
            int left = width, top = height, right = -1, bottom = -1;
            for (int y = 0, offset = channels - 1; y < height; y++)
                for (int x = 0; x < width; x++, offset += channels)
                {
                    if (data[offset] == 0) continue;
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    top = Math.Min(top, y);
                    bottom = y;
                }
            return right < 0 ? Int32Rect.Empty :
                new Int32Rect(left, top, right - left + 1, bottom - top + 1);
        }
    }
}
