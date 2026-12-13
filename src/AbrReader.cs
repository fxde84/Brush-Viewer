using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace BrushViewer
{
    public static class AbrReader
    {
        private const long MaxLibraryPixels = 512L * 1024 * 1024;
        private const int MaxTipPixels = 64 * 1024 * 1024;
        private const int MaxEntries = 20000;

        public static BrushLibrary Read(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var library = (AbrLibrary)Read(stream);
                if (library.Presets.Count != 0)
                {
                    library.Path = path;
                    library.Hash = BrushFiles.Fingerprint(stream);
                }
                return library;
            }
        }

        public static BrushLibrary Read(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if (!stream.CanRead || !stream.CanSeek)
                throw new ArgumentException(AppText.Get("AbrReadableStream"), "stream");
            var input = new Input(stream, stream.Length);
            var state = new ImportState();
            int major = input.UInt16();
            int second = input.UInt16();
            state.Library.Version = major < 6 ? major.ToString() : major + "." + second;
            if (major == 5 && second == 0x1607)
                throw new InvalidDataException(AppText.Get("AbrMacMetadata"));
            if (major == 1 || major == 2)
                ReadLegacy(input, major, second, state);
            else if (major == 6 || major == 7 || major == 9 || major == 10)
            {
                if (second != 1 && second != 2)
                    throw new InvalidDataException(AppText.Get("AbrSubversion", major, second));
                ReadSections(input, second, state);
            }
            else
                throw new InvalidDataException(AppText.Get("AbrVersion", major));
            return state.Finish();
        }

        private sealed class ImportState
        {
            public readonly AbrLibrary Library = new AbrLibrary();
            public readonly List<string> Ids = new List<string>();
            public readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.Ordinal);

            public long PixelCount;
            public int MetadataValues;
            public int Entries;
            public int Procedural;
            private int warningCount;

            public void Warn(string message)
            {
                if (++warningCount <= 40) Library.Warnings.Add(message);
            }

            public BrushLibrary Finish()
            {
                for (int i = 0; i < Ids.Count; i++)
                {
                    string id = Ids[i];
                    string name;
                    if (!String.IsNullOrEmpty(id) && Names.TryGetValue(id, out name))
                        Library.Brushes[i].Name = name;
                }
                Library.Resolve(Ids, Warn, MaxLibraryPixels - PixelCount);
                if (warningCount > 40) Library.Warnings.Add(AppText.Get("AbrMoreWarnings", warningCount - 40));
                if (Procedural > 0) Library.Warnings.Add(AppText.Get("AbrProcedural", Procedural));
                if (Library.Presets.Count == 0 && Library.Brushes.Count == 0 && Library.Warnings.Count == 0)
                    Library.Warnings.Add(AppText.Get("AbrNoEmbeddedTips"));
                return Library;
            }
        }

        private static void ReadLegacy(Input input, int version, int count, ImportState state)
        {
            for (int i = 0; i < count; i++)
            {
                Input entry;
                int type;
                try
                {
                    type = input.UInt16();
                    entry = input.Block(input.UInt32());
                }
                catch (InvalidDataException ex)
                {
                    state.Warn(AppText.Get("AbrPrematureEnd", i + 1, ex.Message));
                    break;
                }
                if (++state.Entries > MaxEntries) { state.Warn(AppText.Get("AbrEntryLimit")); break; }
                try
                {
                    if (type == 2)
                    {
                        entry.Skip(4); // miscellaneous flags
                        int spacing = entry.UInt16();
                        string name = version == 2 ? entry.Unicode() : null;
                        entry.Skip(9); // antialias flag and the obsolete 16-bit rectangle
                        AddSample(entry, state, name, null, spacing > 0 ? spacing : 25);
                    }
                    else if (type == 1) state.Procedural++;
                    else state.Warn(AppText.Get("AbrUnknownType", state.Entries, type));
                }
                catch (InvalidDataException ex) { state.Warn(AppText.Get("AbrSkipped", state.Entries, ex.Message)); }
                entry.Finish();
            }
        }

        private static void ReadSections(Input input, int minor, ImportState state)
        {
            int sections = 0;
            while (input.Remaining > 0)
            {
                if (++sections > MaxEntries) { state.Warn(AppText.Get("AbrSectionLimit")); break; }
                if (input.Remaining < 12 || input.Ascii(4) != "8BIM")
                {
                    state.Warn(AppText.Get("AbrInvalidSection"));
                    break;
                }
                string key = input.Ascii(4);
                long length = input.UInt32();
                if (length > input.Remaining)
                {
                    state.Warn(AppText.Get("AbrIncompleteSection", key));
                    length = input.Remaining;
                }
                Input section = input.Block(length);
                try
                {
                    if (key == "samp")
                        ReadSamples(section, minor, state);
                    else if (key == "desc")
                        new Descriptors(section, state).Read();
                }
                catch (InvalidDataException ex)
                {
                    string field = AppText.Get(key == "desc" ? "AbrPartialNames" : "AbrPartialSection") + " ";
                    state.Warn(field + ex.Message);
                }
                section.Finish();
                // Both padded and unpadded section boundaries occur in exported ABR files.
                for (int i = 0; i < (4 - length % 4) % 4 && input.Remaining > 0; i++)
                    if (!input.TryConsumeZero()) break;
            }
        }

        private static void ReadSamples(Input section, int minor, ImportState state)
        {
            while (section.Remaining > 0)
            {
                if (++state.Entries > MaxEntries) { state.Warn(AppText.Get("AbrEntryLimit")); return; }
                long size = section.UInt32();
                Input entry = section.Block(size);
                try
                {
                    string id = entry.Ascii(entry.Byte());
                    entry.Skip(minor == 1 ? 10 : 264);
                    AddSample(entry, state, null, id);
                }
                catch (InvalidDataException ex) { state.Warn(AppText.Get("AbrSkipped", state.Entries, ex.Message)); }
                entry.Finish();
                section.Skip(Math.Min((4 - size % 4) % 4, section.Remaining));
            }
        }

        private static void AddSample(Input entry, ImportState state, string name, string id, int spacing = 25)
        {
            int top = entry.Int32(), left = entry.Int32();
            long height = (long)entry.Int32() - top, width = (long)entry.Int32() - left;
            if (width <= 0 || height <= 0 || width > 16384 || height > 16384 || width * height > MaxTipPixels)
                throw new InvalidDataException(AppText.Get("AbrDimensions", width, height));
            if (width * height > MaxLibraryPixels - state.PixelCount)
                throw new InvalidDataException(AppText.Get("AbrMaskMemory"));
            int depth = entry.UInt16(), compression = entry.Byte();
            if (depth != 1 && depth != 8 && depth != 16)
                throw new InvalidDataException(AppText.Get("AbrBitDepth", depth));
            if (compression != 0 && compression != 1)
                throw new InvalidDataException(AppText.Get("AbrCompression", compression));
            byte[] alpha = ReadPixels(entry, (int)width, (int)height, depth, compression);
            var sample = new BrushTip
            {
                Name = String.IsNullOrWhiteSpace(name) ? AppText.Get("AbrFallbackName", state.Entries) : name,
                Width = (int)width, Height = (int)height, Alpha = alpha, Spacing = spacing
            };
            state.Library.Brushes.Add(sample);
            state.Library.SampleDepths.Add(sample, depth);
            state.Ids.Add(id);
            state.PixelCount += alpha.Length;
        }

        private static byte[] ReadPixels(Input entry, int width, int height, int depth, int compression)
        {
            int stride = (width * depth + 7) / 8;
            int[] lengths = null;
            byte[] packed = null;
            if (compression == 0)
                entry.Require((long)height * stride);
            else
            {
                entry.Require(height * 2);
                lengths = new int[height];
                int largest = 0;
                long total = 0;
                for (int y = 0; y < height; y++)
                {
                    lengths[y] = entry.UInt16();
                    if (lengths[y] < ((stride + 127) / 128) * 2)
                        throw new InvalidDataException(AppText.Get("AbrPackBitsShort"));
                    largest = Math.Max(largest, lengths[y]);
                    total += lengths[y];
                }
                entry.Require(total);
                packed = new byte[largest];
            }

            var alpha = new byte[width * height];
            if (compression == 0 && depth == 8)
            {
                entry.Read(alpha, 0, alpha.Length);
                return alpha;
            }
            byte[] row = depth == 8 ? alpha : new byte[stride];
            ushort[] samples = depth == 16 ? new ushort[alpha.Length] : null;
            int maximum = 0;
            for (int y = 0; y < height; y++)
            {
                int pixel = y * width;
                int offset = depth == 8 ? pixel : 0;
                if (compression == 0)
                    entry.Read(row, offset, stride);
                else
                {
                    entry.Read(packed, 0, lengths[y]);
                    DecodeRow(packed, lengths[y], row, offset, stride);
                }
                if (depth == 1)
                {
                    for (int x = 0; x < width; x++)
                        alpha[pixel + x] = (row[x / 8] & (128 >> (x % 8))) == 0 ? (byte)0 : (byte)255;
                }
                else if (depth == 16)
                {
                    for (int x = 0; x < width; x++)
                    {
                        ushort value = (ushort)((row[x * 2] << 8) | row[x * 2 + 1]);
                        samples[pixel + x] = value;
                        if (value > maximum) maximum = value;
                    }
                }
            }
            if (samples != null)
            {
                // Photoshop uses 0..32768 internally. Some writers use all 16 bits.
                int scale = maximum > 32768 ? 65535 : 32768;
                for (int i = 0; i < alpha.Length; i++)
                    alpha[i] = (byte)((samples[i] * 255 + scale / 2) / scale);
            }
            return alpha;
        }

        private static void DecodeRow(byte[] packed, int length, byte[] output, int offset, int width)
        {
            int input = 0, position = offset, end = offset + width;
            while (input < length)
            {
                int header = packed[input++];
                if (header == 128) continue;
                int count = header < 128 ? header + 1 : 257 - header;
                if (count > end - position || (header < 128 ? count : 1) > length - input)
                    throw new InvalidDataException(AppText.Get("AbrPackBitsRun"));
                if (header < 128)
                {
                    Buffer.BlockCopy(packed, input, output, position, count);
                    input += count;
                    position += count;
                }
                else
                {
                    byte value = packed[input++];
                    for (int j = 0; j < count; j++) output[position++] = value;
                }
            }
            if (position != end) throw new InvalidDataException(AppText.Get("AbrPackBitsIncomplete"));
        }

        // A block shares the stream cursor with its parent and enforces its own end.
        // Finish() always advances to the declared boundary, including after a skipped entry.
        private sealed class Input
        {
            private readonly Stream stream;
            private readonly long end;
            public Input(Stream stream, long end) { this.stream = stream; this.end = end; }
            public long Remaining { get { return end - stream.Position; } }
            public void Require(long size)
            {
                if (size < 0 || size > Remaining) throw new InvalidDataException(AppText.Get("AbrTruncated"));
            }
            public Input Block(long size) { Require(size); return new Input(stream, stream.Position + size); }
            public void Finish() { stream.Position = end; }
            public void Skip(long size) { Require(size); if (size != 0) stream.Position += size; }
            public bool TryConsumeZero()
            {
                if (Byte() == 0) return true;
                stream.Position--;
                return false;
            }
            public int Byte()
            {
                Require(1);
                int b = stream.ReadByte();
                if (b < 0) throw new InvalidDataException(AppText.Get("UnexpectedEnd"));
                return b;
            }
            public int UInt16() { return (Byte() << 8) | Byte(); }
            public int Int32() { return unchecked((UInt16() << 16) | UInt16()); }
            public uint UInt32() { return unchecked((uint)Int32()); }
            public void Read(byte[] data, int offset, int count)
            {
                Require(count);
                while (count > 0)
                {
                    int n = stream.Read(data, offset, count);
                    if (n <= 0) throw new InvalidDataException(AppText.Get("UnexpectedEnd"));
                    offset += n;
                    count -= n;
                }
            }
            public string Ascii(int size)
            {
                Require(size);
                var bytes = new byte[size];
                Read(bytes, 0, size);
                return Encoding.ASCII.GetString(bytes);
            }
            public long Position { get { return stream.Position; } }
            public double Number(bool single)
            {
                var bytes = new byte[single ? 4 : 8];
                Read(bytes, 0, bytes.Length);
                if (BitConverter.IsLittleEndian) Array.Reverse(bytes);
                return single ? BitConverter.ToSingle(bytes, 0) : BitConverter.ToDouble(bytes, 0);
            }

            // Include even unrecognized settings in the identity. No dependency on list position.
            public string Digest(long start)
            {
                long length = Position - start;
                stream.Position = start;
                using (var hash = SHA256.Create())
                {
                    var block = new byte[Math.Min(length, 8192)];
                    while (length > 0)
                    {
                        int n = (int)Math.Min(length, block.Length);
                        Read(block, 0, n);
                        hash.TransformBlock(block, 0, n, block, 0);
                        length -= n;
                    }
                    hash.TransformFinalBlock(block, 0, 0);
                    return Convert.ToBase64String(hash.Hash);
                }
            }

            public string Key()
            {
                uint size = UInt32();
                if (size > 4096) throw new InvalidDataException(AppText.Get("AbrMetadataKey"));
                return Ascii(size == 0 ? 4 : (int)size);
            }
            public string Unicode()
            {
                long size = (long)UInt32() * 2;
                Require(size);
                int retained = (int)Math.Min(size, 8192);
                var bytes = new byte[retained];
                Read(bytes, 0, retained);
                Skip(size - retained);
                return Encoding.BigEndianUnicode.GetString(bytes).TrimEnd('\0').Trim();
            }
        }

        // A descriptor is committed only after all of its properties have been read.
        // Never use the relative positions of the desc and samp arrays as a join key.
        private sealed class Descriptors
        {
            private readonly Input input;
            private readonly ImportState state;

            internal Descriptors(Input input, ImportState state) { this.input = input; this.state = state; }
            internal void Read()
            {
                if (input.UInt32() != 16) throw new InvalidDataException(AppText.Get("AbrMetadataVersion"));
                Object(0, false);
            }

            private void Count(int depth)
            {
                if (depth > 48 || ++state.MetadataValues > 1000000) throw new InvalidDataException(AppText.Get("AbrMetadataDepth"));
            }

            private AbrFields Object(int depth, bool entry)
            {
                Count(depth);
                long start = input.Position;
                input.Unicode();
                var fields = new AbrFields(input.Key());
                uint count = input.UInt32();
                for (uint i = 0; i < count; i++)
                {
                    string key = input.Key(), type = input.Ascii(4);
                    bool presets = depth == 0 && key == "Brsh" && type == "VlLs";
                    object value = Value(type, depth + 1, presets);
                    if (value != null) fields.Keep(key, value);
                    else fields.Unread = true;
                }
                if (fields.Kind == "sampledBrush")
                {
                    string id = fields.Text("sampledData"), name = fields.Text("Nm  ");
                    if (id != null && name != null && state.Names.Count < MaxEntries && !state.Names.ContainsKey(id))
                        state.Names.Add(id, name);
                }
                if (entry && fields.Kind == "brushPreset")
                {
                    var library = state.Library;
                    if (library.Presets.Count >= MaxEntries) throw new InvalidDataException(AppText.Get("AbrEntryLimit"));
                    var brush = new AbrBrush(library, fields, input.Digest(start));
                    library.Presets.Add(brush);
                }
                return fields;
            }

            private object Value(string type, int depth, bool presetList)
            {
                Count(depth);
                switch (type)
                {
                    case "Objc": case "GlbO": return Object(depth, presetList);
                    case "TEXT": return input.Unicode();
                    case "VlLs":
                        uint count = input.UInt32();
                        for (uint i = 0; i < count; i++) Value(input.Ascii(4), depth + 1, presetList && depth == 1);
                        break;
                    case "bool": return input.Byte() != 0;
                    case "long": return input.Int32();
                    case "comp": input.Skip(8); break;
                    case "doub": return input.Number(false);
                    case "UnFl": case "UntF":
                        string unit = input.Ascii(4);
                        return new AbrMeasure(unit, input.Number(type == "UnFl"));
                    case "enum": input.Key(); input.Key(); break;
                    case "type": case "GlbC": input.Unicode(); input.Key(); break;
                    case "tdta": case "alis": case "Pth ": input.Skip(input.UInt32()); break;
                    default: throw new InvalidDataException(AppText.Get("AbrMetadataType", type));
                }
                return null;
            }
        }
    }
}
