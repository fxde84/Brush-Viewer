using System;
using System.IO;
using System.Threading;

namespace BrushViewer
{
    public static partial class AbrReader
    {
        internal const int MaxPatternPixels = 16 * 1024 * 1024;

        private static InvalidDataException BadPattern()
        {
            return new InvalidDataException(AppText.Get("AbrInvalidPattern"));
        }

        // A pattern is local to this ABR, even when another file uses the same ID.
        private static void ReadPatterns(Input section, ImportState state)
        {
            var library = state.Library;
            while (section.Remaining > 0)
            {
                state.Token.ThrowIfCancellationRequested();
                if (++state.PatternCount > MaxEntries) throw BadPattern();
                long length = section.UInt32();
                var item = section.Block(length);
                string id = null;
                try
                {
                    if (item.UInt32() != 1) throw BadPattern();
                    int mode = item.Int32();
                    int h = item.UInt16(), w = item.UInt16();
                    string title = item.Unicode();
                    id = item.Ascii(item.Byte());
                    if (String.IsNullOrWhiteSpace(id) || id.IndexOf('?') >= 0) throw BadPattern();
                    if (library.Patterns.ContainsKey(id))
                    {
                        library.AmbiguousPatterns.Add(id);
                        throw BadPattern();
                    }
                    if ((mode != 1 && mode != 3) || w < 1 || h < 1 ||
                        w > BrushScaling.MaxEdge || h > BrushScaling.MaxEdge || (long)w * h > MaxPatternPixels)
                        throw BadPattern();
                    long start = item.Position, end = start + item.Remaining;
                    var tip = new BrushTip { Name = title, Width = w, Height = h };
                    if (state.Path == null)
                    {
                        if (state.PixelCount + 4L * w * h > MaxLibraryPixels) throw BadPattern();
                        tip.Bgra = PatternPixels(item, mode, w, h, true, state.Token);
                        state.PixelCount += tip.PixelBytes;
                    }
                    else
                    {
                        PatternPixels(item, mode, w, h, false, state.Token);
                        string digest = item.Digest(start, state.Token);
                        string path = state.Path;
                        tip.ColorSource = new AbrMask(path, state.Length, state.Modified, state.PatternCount, file =>
                        {
                            file.Position = end;
                            var input = new Input(file, end);
                            if (input.Digest(start) != digest) throw AbrMask.Changed(path);
                            file.Position = start;
                            return PatternPixels(input, mode, w, h, true, CancellationToken.None);
                        });
                    }
                    library.Patterns.Add(id, tip);
                }
                catch (InvalidDataException ex)
                {
                    if (id != null) library.Patterns[id] = null;
                    state.Warn(ex.Message);
                }
                item.Finish();
                section.Skip(Math.Min((4 - length % 4) % 4, section.Remaining));
            }
        }

        // Photoshop virtual memory array list. Channels are planar, with optional
        // transparency in the last slot. Validate PackBits before exposing a link.
        private static byte[] PatternPixels(Input item, int mode, int w, int h, bool load, CancellationToken token)
        {
            if (item.UInt32() != 3 || item.UInt32() != item.Remaining) throw BadPattern();
            int top = item.Int32(), left = item.Int32();
            if (item.Int32() != (long)top + h || item.Int32() != (long)left + w) throw BadPattern();
            int channels = item.Int32();
            if (channels < mode || channels > 64) throw BadPattern();
            byte[] data = load ? new byte[4 * w * h] : null;
            if (load) for (int i = 3; i < data.Length; i += 4) data[i] = 255;
            for (int index = 0; index < channels + 2; index++)
            {
                int present = item.Int32();
                if (present != 0 && present != 1) throw BadPattern();
                long size = present == 0 ? 0 : item.UInt32();
                if (size == 0)
                {
                    if (index < mode) throw BadPattern();
                    continue;
                }
                var plane = item.Block(size);
                bool alpha = index == channels + 1;
                if ((!alpha && index >= mode) || plane.Int32() != 8 ||
                    plane.Int32() != top || plane.Int32() != left ||
                    plane.Int32() != (long)top + h || plane.Int32() != (long)left + w ||
                    plane.UInt16() != 8) throw BadPattern();
                int compression = plane.Byte();
                if (compression > 1) throw BadPattern();
                int[] lengths = CheckRows(plane, w, h, 8, compression);
                byte[] packed = lengths == null ? null : new byte[System.Linq.Enumerable.Max(lengths)];
                byte[] row = load ? new byte[w] : null;
                for (int y = 0; y < h; y++)
                {
                    token.ThrowIfCancellationRequested();
                    if (packed != null)
                    {
                        plane.Read(packed, 0, lengths[y]);
                        DecodeRow(packed, lengths[y], row, 0, w);
                    }
                    else if (load) plane.Read(row, 0, w);
                    else plane.Skip(w);
                    if (!load) continue;
                    int dest = y * w * 4 + (alpha ? 3 : 2 - index);
                    for (int x = 0; x < w; x++, dest += 4)
                    {
                        data[dest] = row[x];
                        if (!alpha && mode == 1) data[dest - 2] = data[dest - 1] = row[x];
                    }
                }
                if (plane.Remaining != 0) throw BadPattern();
            }
            if (item.Remaining != 0) throw BadPattern();
            return data;
        }
    }
}
