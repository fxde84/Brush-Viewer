using System;
using System.IO;
using System.Threading;

namespace BrushViewer
{
    public static class BrushScaling
    {
        public const int MaxEdge = 16384;
        internal const long MaxPixels = 64L * 1024 * 1024;

        public static void Dimensions(BrushTip tip, int edge, out int width, out int height)
        {
            if (tip == null) throw new ArgumentNullException("tip");
            if (edge < 0 || edge > MaxEdge) throw new ArgumentOutOfRangeException("edge");
            if (tip.Width <= 0 || tip.Height <= 0) throw new InvalidDataException("Die ursprüngliche Pinselgröße ist ungültig.");
            width = tip.Width;
            height = tip.Height;
            if (edge != 0)
            {
                double scale = (double)edge / Math.Max(width, height);
                width = Math.Max(1, (int)Math.Round(width * scale, MidpointRounding.AwayFromZero));
                height = Math.Max(1, (int)Math.Round(height * scale, MidpointRounding.AwayFromZero));
            }
            if (width <= 0 || height <= 0 || (long)width * height > MaxPixels)
                throw new InvalidDataException("Die Zielauflösung darf höchstens 64 MiPixel umfassen.");
        }

        internal static void ValidateExportSize(BrushTip tip, int edge, BrushImageFormat format)
        {
            int width, height;
            Dimensions(tip, edge, out width, out height);
            if (format == BrushImageFormat.Gbr && Math.Max(width, height) > GimpBrushes.MaxGimpAxis)
                throw new InvalidDataException("Für GBR sind höchstens 10.000 Pixel pro Seite möglich.");
        }

        public static BrushTip Resize(BrushTip tip, int edge)
        {
            return Resize(tip, edge, CancellationToken.None);
        }

        internal static BrushTip Resize(BrushTip tip, int edge, CancellationToken cancellation)
        {
            BrushImages.Validate(tip);
            int width, height;
            Dimensions(tip, edge, out width, out height);
            if (width == tip.Width && height == tip.Height) return tip;

            int channels = tip.Bgra == null ? 1 : 4;
            var source = tip.Bgra ?? tip.Alpha;
            var pixels = new byte[checked(width * height * channels)];
            var columns = Samples(tip.Width, width);
            var rows = Samples(tip.Height, height);
            int stride = width * channels;
            // Four horizontally filtered rows suffice for a cubic vertical sample. The
            // area filter accumulates wider spans one source row at a time.
            var cache = new[] { new double[stride], new double[stride], new double[stride], new double[stride] };
            var cachedRows = new[] { -1, -1, -1, -1 };
            var sums = new double[stride];

            for (int y = 0; y < height; y++)
            {
                cancellation.ThrowIfCancellationRequested();
                Array.Clear(sums, 0, stride);
                var span = rows[y];
                for (int k = 0; k < span.Weights.Length; k++)
                {
                    int sourceY = span.First + k;
                    int slot = sourceY % cache.Length;
                    double[] row = cache[slot];
                    if (cachedRows[slot] != sourceY)
                    {
                        FilterRow(source, sourceY * tip.Width * channels, channels, columns, row);
                        cachedRows[slot] = sourceY;
                    }
                    double weight = span.Weights[k];
                    for (int i = 0; i < stride; i++) sums[i] += row[i] * weight;
                }

                if (span.Cubic)
                {
                    double[] above = cache[span.Left % cache.Length], below = cache[span.Right % cache.Length];
                    for (int i = 0; i < stride; i++) sums[i] = Between(sums[i], above[i], below[i]);
                }

                if (channels == 1)
                {
                    for (int x = 0; x < width; x++) pixels[y * stride + x] = ToByte(sums[x]);
                }
                else
                {
                    for (int i = 0; i < stride; i += 4)
                    {
                        int target = y * stride + i;
                        double alpha = sums[i + 3];
                        pixels[target + 3] = ToByte(alpha);
                        if (pixels[target + 3] == 0) continue;
                        for (int c = 0; c < 3; c++) pixels[target + c] = ToByte(sums[i + c] * 255 / alpha);
                    }
                }
            }

            return new BrushTip
            {
                Name = tip.Name, Spacing = tip.Spacing, Width = width, Height = height,
                Alpha = channels == 1 ? pixels : null, Bgra = channels == 4 ? pixels : null
            };
        }

        private static void FilterRow(byte[] source, int offset, int channels, Span[] columns, double[] target)
        {
            for (int x = 0; x < columns.Length; x++)
            {
                var span = columns[x];
                for (int c = 0; c < channels; c++)
                {
                    double sum = 0;
                    for (int k = 0; k < span.Weights.Length; k++)
                        sum += span.Weights[k] * Component(source, offset + (span.First + k) * channels, channels, c);
                    if (span.Cubic)
                        sum = Between(sum, Component(source, offset + span.Left * channels, channels, c),
                            Component(source, offset + span.Right * channels, channels, c));
                    target[x * channels + c] = sum;
                }
            }
        }

        private static double Component(byte[] source, int offset, int channels, int component)
        {
            // Work in premultiplied BGRA, so hidden color cannot tint a transparent edge.
            return channels == 4 && component < 3 ? source[offset + component] * source[offset + 3] / 255.0 : source[offset + component];
        }

        private static double Between(double value, double a, double b)
        {
            return Math.Max(Math.Min(a, b), Math.Min(Math.Max(a, b), value));
        }

        private static byte ToByte(double value)
        {
            return (byte)Math.Max(0, Math.Min(255, (int)(value + 0.5)));
        }

        private sealed class Span
        {
            public int First, Left, Right;
            public double[] Weights;
            public bool Cubic;
        }

        private static Span[] Samples(int source, int target)
        {
            var spans = new Span[target];
            double step = (double)source / target;
            for (int i = 0; i < target; i++)
            {
                if (target <= source)
                {
                    double start = i * step, end = Math.Min(source, (i + 1) * step);
                    int first = (int)Math.Floor(start);
                    var weights = new double[(int)Math.Ceiling(end) - first];
                    for (int k = 0; k < weights.Length; k++)
                        weights[k] = (Math.Min(end, first + k + 1) - Math.Max(start, first + k)) / step;
                    spans[i] = new Span { First = first, Weights = weights };
                }
                else
                {
                    double center = (i + 0.5) * step - 0.5;
                    int left = (int)Math.Floor(center);
                    int first = Math.Max(0, left - 1), last = Math.Min(source - 1, left + 2);
                    var weights = new double[last - first + 1];
                    for (int k = left - 1; k <= left + 2; k++)
                        weights[Math.Min(last, Math.Max(first, k)) - first] += CubicWeight(Math.Abs(center - k));
                    spans[i] = new Span
                    {
                        First = first, Weights = weights, Cubic = true,
                        Left = Math.Max(0, left), Right = Math.Min(source - 1, left + 1)
                    };
                }
            }
            return spans;
        }

        private static double CubicWeight(double x)
        {
            // Catmull–Rom; the sample is bounded by the adjacent source pixels to prevent ringing.
            if (x <= 1) return ((1.5 * x - 2.5) * x) * x + 1;
            return x < 2 ? ((-0.5 * x + 2.5) * x - 4) * x + 2 : 0;
        }
    }
}
