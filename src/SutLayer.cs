using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace BrushViewer
{
    // A material layer can also contain a PNG canvas preview. Only an unambiguous,
    // populated Offscreen record with validated tiles qualifies as an original.
    internal static class SutLayer
    {
        private const int Page = 1024, Tile = 256, Plane = Tile * Tile;
        private static readonly byte[] Parameter = Encoding.BigEndianUnicode.GetBytes("Parameter");
        private static readonly byte[] Begin = Encoding.BigEndianUnicode.GetBytes("BlockDataBeginChunk");
        private static readonly byte[] End = Encoding.BigEndianUnicode.GetBytes("BlockDataEndChunk");
        private static readonly byte[] Magic = { 137, 67, 50, 70, 13, 10, 26, 10 };

        private static void Check(bool valid)
        {
            if (!valid) throw new InvalidDataException(AppText.Get("SutLayer"));
        }

        private static bool At(byte[] data, int pos, byte[] pattern)
        {
            if (pos < 0 || pos > data.Length - pattern.Length) return false;
            for (int i = 0; i < pattern.Length; i++) if (data[pos + i] != pattern[i]) return false;
            return true;
        }

        internal static int Number(byte[] data, int pos)
        {
            Check(pos >= 0 && pos <= data.Length - 4);
            return (data[pos] << 24) | (data[pos + 1] << 16) | (data[pos + 2] << 8) | data[pos + 3];
        }

        internal static BrushTip Read(byte[] data, string name, long budget)
        {
            Check(At(data, 0, Magic));
            int start = 0, length = 0;
            for (int pos = 8; pos < data.Length; )
            {
                Check(data.Length - pos >= 12);
                int size = BitConverter.ToInt32(data, pos);
                Check(size >= 0 && size <= data.Length - pos - 12);
                Check(~StoredZip.UpdateCrc(UInt32.MaxValue, data, size + 4, pos + 4) == BitConverter.ToUInt32(data, pos + 8 + size));
                string type = Encoding.ASCII.GetString(data, pos + 4, 4);
                if (type == "dATA" && size >= 2 && BitConverter.ToUInt16(data, pos + 8) == 0)
                {
                    // In this C2F layout the first five pages are unavailable.
                    Check(start == 0 && pos == 5162 && (size - 2) % Page == 0);
                    start = pos + 10;
                    length = size - 2;
                }
                pos += 12 + size;
                if (pos == data.Length) Check(type == "TAIL");
            }
            Check(start > 0);
            BrushTip result = null;
            int remaining = length;
            for (int page = start; page < start + length; page += Page)
            {
                if (data[page] != 13) continue; // SQLite table leaf
                int cells = (data[page + 3] << 8) | data[page + 4];
                if (cells > (Page - 8) / 2) continue;
                for (int i = 0; i < cells; i++)
                {
                    int pointer = page + 8 + 2 * i;
                    int cell = page + (data[pointer] << 8) + data[pointer + 1];
                    if (cell < page + 8 + cells * 2 || cell > page + Page - 50) continue;
                    var record = Offscreen(data, cell, page + Page, start, length, ref remaining);
                    if (record == null) continue;
                    var decoded = Decode(record, budget);
                    if (decoded == null) continue;
                    Check(result == null);
                    result = decoded;
                }
            }
            Check(result != null);
            result.Name = name;
            return result;
        }

        private static int Varint(byte[] data, ref int pos, int end)
        {
            int value = 0;
            for (int i = 0; i < 5 && pos < end; i++)
            {
                byte next = data[pos++];
                if (value > Int32.MaxValue >> 7) return -1;
                value = (value << 7) | (next & 127);
                if (next < 128) return value;
            }
            return -1;
        }

        // Match the six-column record header before following any overflow chain.
        // Return just the two BLOBs (attributes, then blocks) in one buffer.
        private static byte[] Offscreen(byte[] data, int pos, int end, int start, int length, ref int remaining)
        {
            int size = Varint(data, ref pos, end);
            if (size < 200 || Varint(data, ref pos, end) < 0) return null;
            int payload = pos;
            int header = Varint(data, ref pos, end);
            if (header < 7 || header > 20 || Varint(data, ref pos, end) != 0) return null;
            int skip = header;
            for (int i = 0; i < 3; i++)
            {
                int type = Varint(data, ref pos, end);
                if (type < 0 || type > 9 || type == 7) return null;
                skip += type >= 8 ? 0 : type == 6 ? 8 : type == 5 ? 6 : type;
            }
            int attr = Varint(data, ref pos, end), blocks = Varint(data, ref pos, end);
            if (pos != payload + header || attr < 392 || blocks < 12 || ((attr | blocks) & 1) != 0 ||
                size != skip + (attr - 12L) / 2 + (blocks - 12L) / 2 ||
                !At(data, payload + skip + 20, Parameter)) return null;
            Check(size <= remaining);
            remaining -= size;
            // SQLite local payload limits for a 1024-byte page without reserved bytes.
            int local = size;
            if (size > Page - 35)
            {
                local = 103 + (size - 103) % (Page - 4);
                if (local > Page - 35) local = 103;
            }
            Check(payload + local + (local < size ? 4 : 0) <= end);
            var record = new byte[size - skip];
            Buffer.BlockCopy(data, payload + skip, record, 0, local - skip);
            int next = payload + local;
            var seen = new HashSet<int>();
            while (local < size)
            {
                int page = Number(data, next);
                Check(page >= 6 && page - 6 < length / Page && seen.Add(page));
                next = start + (page - 6) * Page;
                int count = Math.Min(size - local, Page - 4);
                Buffer.BlockCopy(data, next + 4, record, local - skip, count);
                local += count;
            }
            if (seen.Count != 0) Check(Number(data, next) == 0);
            int parameterSize = Number(record, 4);
            Check(Number(record, 0) == 16 && (parameterSize == 94 || parameterSize == 98 || parameterSize == 102) && Number(record, 8) == 42 &&
                Number(record, 12) == (attr - 12) / 2 - 16 - parameterSize - 42);
            return record;
        }

        private static BrushTip Decode(byte[] record, long budget)
        {
            int width = Number(record, 38), height = Number(record, 42);
            int columns = Number(record, 46), rows = Number(record, 50);
            Check(width > 0 && height > 0 && width <= BrushScaling.MaxEdge && height <= BrushScaling.MaxEdge &&
                (long)width * height <= BrushScaling.MaxPixels && columns == (width + 255) / Tile && rows == (height + 255) / Tile);
            int count = rows * columns;
            Check(Number(record, 12) == 34 + 4 * count);
            // Parameter records differ in length across material versions.
            int sizes = 16 + Number(record, 4) + 42 + 34;
            int pos = sizes + count * 4;
            int format = Number(record, 54), planes = Number(record, 66);
            BrushTip result = null;
            for (int i = 0; i < count; i++)
            {
                int size = Number(record, pos);
                Check(size >= 104 && size <= record.Length - pos && size == Number(record, sizes + 4 * i) &&
                    At(record, pos + 8, Begin) && At(record, pos + size - 34, End) && Number(record, pos + 46) == i);
                int present = Number(record, pos + 62);
                Check((present == 0 && size == 104) || (present == 1 && size > 118));
                if (present == 1)
                {
                    // Every layout starts with a separate opacity plane. Color tiles
                    // carry interleaved BGRX after it. X is padding, never alpha.
                    Check(Number(record, pos + 50) == planes * Plane);
                    Check((format == 1 && planes == 1 && Number(record, 62) == 0) ||
                        (format == 17 && planes == 2 && Number(record, 62) == 1) ||
                        (format == 33 && planes == 5 && Number(record, 62) == 4));
                    if (result == null)
                    {
                        if (width * height * (planes == 1 ? 1L : 4L) > budget) throw new IOException(AppText.Get("LibraryCapacity"));
                        result = new BrushTip { Width = width, Height = height };
                        if (planes == 1) result.Alpha = new byte[width * height];
                        else result.Bgra = new byte[width * height * 4];
                    }
                    Check(Number(record, pos + 66) == size - 108 && BitConverter.ToInt32(record, pos + 70) == size - 112);
                    var pixels = Inflate(record, pos + 74, size - 112, planes);
                    int left = (i % columns) * Tile, top = (i / columns) * Tile;
                    for (int y = 0; y < Tile && top + y < height; y++)
                        for (int x = 0; x < Tile && left + x < width; x++)
                        {
                            int source = y * Tile + x, target = (top + y) * width + left + x;
                            if (planes == 1)
                            {
                                result.Alpha[target] = pixels[source];
                                continue;
                            }
                            target *= 4;
                            if (planes == 5)
                            {
                                int color = Plane + 4 * source;
                                result.Bgra[target] = pixels[color];
                                result.Bgra[target + 1] = pixels[color + 1];
                                result.Bgra[target + 2] = pixels[color + 2];
                            }
                            else result.Bgra[target] = result.Bgra[target + 1] = result.Bgra[target + 2] = pixels[Plane + source];
                            result.Bgra[target + 3] = pixels[source];
                        }
                }
                pos += size;
            }
            return result;
        }

        private static byte[] Inflate(byte[] data, int start, int length, int planes)
        {
            Check(data[start] == 120 && ((120 << 8) + data[start + 1]) % 31 == 0);
            var tile = new byte[planes * Plane];
            using (var stream = new MemoryStream(data, start + 2, length - 6))
            using (var deflate = new DeflateStream(stream, CompressionMode.Decompress))
            {
                for (int offset = 0; offset < tile.Length; )
                {
                    int n = deflate.Read(tile, offset, tile.Length - offset);
                    Check(n != 0);
                    offset += n;
                }
                Check(deflate.ReadByte() == -1);
            }
            uint a = 1, b = 0;
            foreach (byte value in tile) { a = (a + value) % 65521; b = (b + a) % 65521; }
            Check(((b << 16) | a) == unchecked((uint)Number(data, start + length - 4)));
            return tile;
        }
    }
}
