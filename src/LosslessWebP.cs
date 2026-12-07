using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BrushViewer
{
    // Managed VP8L encoder. Predict channel values from the left neighbor, encode
    // repeated residuals as backward copies and entropy-code the remaining bytes.
    // https://www.rfc-editor.org/rfc/rfc9649.html
    public static class LosslessWebP
    {
        public static void Write(Stream output, BrushTip tip)
        {
            if (output == null) throw new ArgumentNullException("output");
            if (tip == null) throw new ArgumentNullException("tip");
            if (tip.Width < 1 || tip.Width > 16384 || tip.Height < 1 || tip.Height > 16384)
                throw new InvalidDataException("WebP unterstützt Bildmaße von 1 bis 16.384 Pixeln pro Achse.");
            long pixels = (long)tip.Width * tip.Height;
            if (tip.Bgra == null ? tip.Alpha == null || tip.Alpha.LongLength != pixels : tip.Bgra.LongLength != 4 * pixels)
                throw new InvalidDataException("Die Bilddaten stimmen nicht mit den angegebenen Pinselmaßen überein.");

            var encoder = new Encoder(tip);
            encoder.Encode(output);
        }

        private sealed class Encoder
        {
            private readonly BrushTip tip;
            private readonly int[][] counts = { new int[280], new int[256], new int[256], new int[256] };
            private readonly Tree[] trees = new Tree[4];
            private bool hasAlpha;
            private long extraBits;
            private Bits writer;

            public Encoder(BrushTip tip) { this.tip = tip; }

            public void Encode(Stream output)
            {
                Scan();
                for (int c = 0; c < trees.Length; c++) trees[c] = new Tree(counts[c]);

                // Knowing the exact payload length lets us stream even very large
                // brushes directly into RIFF, including to a non-seekable output.
                var header = new Bits(null);
                Header(header);
                long totalBits = header.Count + extraBits;
                for (int c = 0; c < trees.Length; c++)
                    for (int i = 0; i < counts[c].Length; i++)
                        totalBits += (long)counts[c][i] * trees[c].Lengths[i];
                uint size = checked((uint)(5 + (totalBits + 7) / 8));
                using (var riff = new BinaryWriter(output, Encoding.UTF8, true))
                {
                    riff.Write(Encoding.ASCII.GetBytes("RIFF"));
                    riff.Write(12u + size + size % 2);
                    riff.Write(Encoding.ASCII.GetBytes("WEBPVP8L"));
                    riff.Write(size);
                    riff.Write((byte)0x2F);
                    riff.Write((uint)(tip.Width - 1) | (uint)(tip.Height - 1) << 14 | (hasAlpha ? 1u << 28 : 0));
                    writer = new Bits(output);
                    Header(writer);
                    Scan();
                    writer.Finish();
                    if ((size & 1) != 0) riff.Write((byte)0);
                }
            }

            private void Header(Bits bits)
            {
                bits.Put(1, 1); // predictor transform
                bits.Put(0, 2);
                bits.Put(7, 3); // constant prediction map, blocks of 512 pixels
                bits.Put(0, 1); // no color cache in the prediction map
                Simple(bits, 1, -1); // green 1 = left predictor
                for (int i = 0; i < 4; i++) Simple(bits, 0, -1);
                // A constant map consumes no pixel bits.
                bits.Put(0, 3); // no further transforms, cache or meta prefix image
                foreach (var tree in trees) tree.WriteHeader(bits);
                Simple(bits, 1, -1); // distance code 2 = previous scanline-order pixel
            }

            private uint Pixel(int index)
            {
                if (tip.Bgra == null) return (uint)tip.Alpha[index] << 24;
                byte[] p = tip.Bgra;
                int i = index * 4;
                return (uint)(p[i] | p[i + 1] << 8 | p[i + 2] << 16 | p[i + 3] << 24);
            }

            private void Scan()
            {
                uint last = 0;
                int run = 0;
                for (int y = 0; y < tip.Height; y++)
                {
                    int row = y * tip.Width;
                    uint prediction = y == 0 ? 0xFF000000 : Pixel(row - tip.Width);
                    for (int x = 0; x < tip.Width; x++)
                    {
                        uint value = Pixel(row + x);
                        if ((value >> 24) != 255) hasAlpha = true;
                        // Subtract pairs of channels independently, with one guard byte
                        // per channel preventing borrow across component boundaries.
                        uint low = (0x01000100u + (value & 0xFF00FF) - (prediction & 0xFF00FF)) & 0xFF00FF;
                        uint high = (0x01000100u + ((value >> 8) & 0xFF00FF) - ((prediction >> 8) & 0xFF00FF)) & 0xFF00FF;
                        uint residual = low | (high << 8);
                        prediction = value;
                        if (run > 0 && last != residual) { EmitRun(last, run); run = 0; }
                        last = residual;
                        run++;
                    }
                }
                EmitRun(last, run);
            }

            private void EmitRun(uint pixel, int run)
            {
                int literals = run < 5 ? run : 1;
                int green = (int)(pixel >> 8) & 255, red = (int)(pixel >> 16) & 255;
                int blue = (int)pixel & 255, alpha = (int)(pixel >> 24);
                if (writer == null)
                {
                    counts[0][green] += literals;
                    counts[1][red] += literals;
                    counts[2][blue] += literals;
                    counts[3][alpha] += literals;
                }
                else for (int i = 0; i < literals; i++)
                {
                    trees[0].Symbol(writer, green);
                    trees[1].Symbol(writer, red);
                    trees[2].Symbol(writer, blue);
                    trees[3].Symbol(writer, alpha);
                }
                int remaining = run - literals;
                while (remaining > 0)
                {
                    int length = Math.Min(4096, remaining);
                    int code = LengthPrefixes[length];
                    int bits = Math.Max(0, (code >> 1) - 1);
                    if (writer == null) { counts[0][256 + code]++; extraBits += bits; }
                    else
                    {
                        trees[0].Symbol(writer, 256 + code);
                        writer.Put((length - 1) & ((1 << bits) - 1), bits);
                    }
                    remaining -= length;
                }
            }
        }

        private static readonly byte[] LengthPrefixes = BuildLengthPrefixes();
        private static byte[] BuildLengthPrefixes()
        {
            var codes = new byte[4097];
            int length = 1;
            for (byte code = 0; code < 24; code++)
            {
                int count = 1 << Math.Max(0, (code >> 1) - 1);
                for (int i = 0; i < count; i++) codes[length++] = code;
            }
            return codes;
        }

        private static void Simple(Bits bits, int first, int second)
        {
            bits.Put(1, 1);
            bits.Put(second >= 0 ? 1 : 0, 1);
            bits.Put(first > 1 ? 1 : 0, 1);
            bits.Put(first, first > 1 ? 8 : 1);
            if (second >= 0) bits.Put(second, 8);
        }

        // Frequency-balanced canonical prefix tree. Limit subtree sizes explicitly
        // so even very skewed distributions respect the VP8L maximum of 15 bits.
        private sealed class Tree
        {
            public readonly int[] Lengths;
            private readonly int[] codes;
            private readonly int first, second, used;
            private static readonly int[] MetaOrder = { 17,18,0,1,2,3,4,5,16,6,7,8,9,10,11,12,13,14,15 };
            // A complete fixed tree for header lengths and repeat tokens.
            private static readonly int[] MetaLengths = { 4,4,4,4,4,4,4,4,4,4,4,4,4,5,5,5,5,5,5 };
            private static readonly int[] MetaCodes = Canonical(MetaLengths);

            public Tree(int[] frequencies)
            {
                Lengths = new int[frequencies.Length];
                var symbols = new List<int>();
                for (int i = 0; i < frequencies.Length; i++)
                    if (frequencies[i] != 0) symbols.Add(i);
                used = symbols.Count;
                first = symbols[0];
                second = used > 1 ? symbols[1] : -1;
                symbols.Sort((a, b) => frequencies[b].CompareTo(frequencies[a]));
                var sums = new long[used + 1];
                for (int i = 0; i < used; i++) sums[i + 1] = sums[i] + frequencies[symbols[i]];
                AssignLengths(symbols, sums, 0, used, 0);
                codes = Canonical(Lengths);
            }

            private void AssignLengths(List<int> symbols, long[] sums, int start, int end, int depth)
            {
                if (end - start == 1) { Lengths[symbols[start]] = depth; return; }
                int capacity = 1 << (14 - depth);
                int split = Math.Max(start + 1, end - capacity);
                int limit = Math.Min(end - 1, start + capacity);
                long center = sums[start] + sums[end];
                while (split < limit && sums[split] + sums[split + 1] <= center) split++;
                AssignLengths(symbols, sums, start, split, depth + 1);
                AssignLengths(symbols, sums, split, end, depth + 1);
            }

            public void Symbol(Bits bits, int symbol) { bits.Put(codes[symbol], Lengths[symbol]); }

            public void WriteHeader(Bits bits)
            {
                if (used <= 2 && first < 256 && second < 256) { Simple(bits, first, second); return; }
                bits.Put(0, 1);
                bits.Put(15, 4); // transmit all 19 meta lengths
                foreach (int i in MetaOrder) bits.Put(MetaLengths[i], 3);
                bits.Put(0, 1); // full alphabet
                for (int i = 0; i < Lengths.Length; )
                {
                    int length = Lengths[i], run = 1;
                    while (i + run < Lengths.Length && Lengths[i + run] == length) run++;
                    i += run;
                    if (length != 0) { Meta(bits, length); run--; }
                    while (run >= 3)
                    {
                        int token = length != 0 ? 16 : run >= 11 ? 18 : 17;
                        int baseRun = token == 18 ? 11 : 3;
                        int width = token == 16 ? 2 : token == 17 ? 3 : 7;
                        int chunk = Math.Min(run, baseRun + (1 << width) - 1);
                        Meta(bits, token);
                        bits.Put(chunk - baseRun, width);
                        run -= chunk;
                    }
                    while (run-- > 0) Meta(bits, length);
                }
            }

            private static void Meta(Bits bits, int symbol) { bits.Put(MetaCodes[symbol], MetaLengths[symbol]); }

            private static int[] Canonical(int[] lengths)
            {
                var counts = new int[16];
                foreach (int n in lengths) if (n > 0) counts[n]++;
                var next = new int[16];
                for (int n = 1; n <= 15; n++) next[n] = (next[n - 1] + counts[n - 1]) << 1;
                var result = new int[lengths.Length];
                for (int i = 0; i < result.Length; i++)
                {
                    int n = lengths[i], value = next[n]++;
                    for (int b = 0; b < n; b++)
                        result[i] = (result[i] << 1) | ((value >> b) & 1);
                }
                return result;
            }
        }

        private sealed class Bits
        {
            private readonly Stream output;
            private readonly byte[] buffer = new byte[8192];
            private int cursor, pending, word;
            public long Count { get; private set; }

            public Bits(Stream output) { this.output = output; }

            public void Put(int value, int width)
            {
                Count += width;
                if (output == null || width == 0) return;
                word |= value << pending;
                pending += width;
                while (pending >= 8)
                {
                    buffer[cursor++] = (byte)word;
                    word >>= 8;
                    pending -= 8;
                    if (cursor == buffer.Length) { output.Write(buffer, 0, cursor); cursor = 0; }
                }
            }

            public void Finish()
            {
                if (pending > 0) buffer[cursor++] = (byte)word;
                if (cursor > 0) output.Write(buffer, 0, cursor);
            }
        }
    }
}
