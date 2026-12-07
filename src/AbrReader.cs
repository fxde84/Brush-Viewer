using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BrushViewer
{
    public sealed class BrushTip
    {
        public string Name { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        // A mask uses Alpha. A color stamp stores four straight (unpremultiplied)
        // bytes per pixel in Bgra, including its original alpha channel.
        public byte[] Alpha { get; set; }
        public byte[] Bgra { get; set; }
        public int Spacing { get; set; }

        public BrushTip() { Spacing = 25; }
    }

    public sealed class BrushLibrary
    {
        public List<BrushTip> Brushes { get; private set; }
        public List<string> Warnings { get; private set; }

        public BrushLibrary()
        {
            Brushes = new List<BrushTip>();
            Warnings = new List<string>();
        }
    }

    public static class AbrReader
    {
        private const long MaxLibraryPixels = 512L * 1024 * 1024;
        private const int MaxTipPixels = 64 * 1024 * 1024;
        private const int MaxEntries = 20000;

        public static BrushLibrary Read(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                return Read(stream);
        }

        public static BrushLibrary Read(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if (!stream.CanRead || !stream.CanSeek)
                throw new ArgumentException("Zum Lesen wird ein lesbarer, positionierbarer Stream benötigt.", "stream");
            var input = new Input(stream, stream.Length);
            var state = new ImportState();
            int major = input.UInt16();
            int second = input.UInt16();
            if (major == 5 && second == 0x1607)
                throw new InvalidDataException("Diese Datei enthält macOS-Begleitdaten. Öffne die gleichnamige ABR-Datei außerhalb des Ordners __MACOSX.");
            if (major == 1 || major == 2)
                ReadLegacy(input, major, second, state);
            else if (major == 6 || major == 7 || major == 9 || major == 10)
            {
                if (second != 1 && second != 2)
                    throw new InvalidDataException("Die ABR-Unterversion " + major + "." + second + " wird nicht unterstützt.");
                ReadSections(input, second, state);
            }
            else
                throw new InvalidDataException("Unbekannte ABR-Version " + major + ". Unterstützt werden 1, 2, 6, 7, 9 und 10.");
            return state.Finish();
        }

        private sealed class ImportState
        {
            public readonly BrushLibrary Library = new BrushLibrary();
            public readonly List<string> Ids = new List<string>();
            public readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.Ordinal);
            public readonly Dictionary<string, string> PresetNames = new Dictionary<string, string>(StringComparer.Ordinal);
            public long PixelCount;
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
                    if (!String.IsNullOrEmpty(id) && (PresetNames.TryGetValue(id, out name) || Names.TryGetValue(id, out name)))
                        Library.Brushes[i].Name = name;
                }
                if (warningCount > 40) Library.Warnings.Add((warningCount - 40) + " weitere Hinweise.");
                if (Procedural > 0) Library.Warnings.Add(Procedural + " parametrische Pinselvorgabe(n) enthalten keine eigene Bildmaske.");
                if (Library.Brushes.Count == 0 && Library.Warnings.Count == 0)
                    Library.Warnings.Add("Diese Bibliothek enthält keine eingebetteten Pinselspitzen.");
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
                    state.Warn("Die Bibliothek endet vor Eintrag " + (i + 1) + ". " + ex.Message);
                    break;
                }
                if (++state.Entries > MaxEntries) { state.Warn("Das Eintragslimit wurde erreicht."); break; }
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
                    else state.Warn("Eintrag " + state.Entries + " hat einen unbekannten Pinseltyp (" + type + ").");
                }
                catch (InvalidDataException ex) { state.Warn("Pinsel " + state.Entries + " übersprungen. " + ex.Message); }
                entry.Finish();
            }
        }

        private static void ReadSections(Input input, int minor, ImportState state)
        {
            int sections = 0;
            while (input.Remaining > 0)
            {
                if (++sections > MaxEntries) { state.Warn("Das Abschnittslimit wurde erreicht."); break; }
                if (input.Remaining < 12 || input.Ascii(4) != "8BIM")
                {
                    state.Warn("Ungültiger oder unvollständiger ABR-Abschnitt.");
                    break;
                }
                string key = input.Ascii(4);
                long length = input.UInt32();
                if (length > input.Remaining)
                {
                    state.Warn("Der ABR-Abschnitt „" + key + "“ ist unvollständig.");
                    length = input.Remaining;
                }
                Input section = input.Block(length);
                try
                {
                    if (key == "samp")
                        ReadSamples(section, minor, state);
                    else if (key == "desc")
                        new DescriptorNames(section, state).Read();
                }
                catch (InvalidDataException ex)
                {
                    string field = key == "desc" ? "Pinselbezeichnungen nur teilweise lesbar. " : "Pinselabschnitt unvollständig. ";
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
                if (++state.Entries > MaxEntries) { state.Warn("Das Eintragslimit wurde erreicht."); return; }
                long size = section.UInt32();
                Input entry = section.Block(size);
                try
                {
                    string id = entry.Ascii(entry.Byte());
                    entry.Skip(minor == 1 ? 10 : 264);
                    AddSample(entry, state, null, id);
                }
                catch (InvalidDataException ex) { state.Warn("Pinsel " + state.Entries + " übersprungen. " + ex.Message); }
                entry.Finish();
                section.Skip(Math.Min((4 - size % 4) % 4, section.Remaining));
            }
        }

        private static void AddSample(Input entry, ImportState state, string name, string id, int spacing = 25)
        {
            int top = entry.Int32(), left = entry.Int32();
            long height = (long)entry.Int32() - top, width = (long)entry.Int32() - left;
            if (width <= 0 || height <= 0 || width > 16384 || height > 16384 || width * height > MaxTipPixels)
                throw new InvalidDataException("Ungültige oder zu große Bildabmessungen (" + width + " × " + height + ").");
            if (width * height > MaxLibraryPixels - state.PixelCount)
                throw new InvalidDataException("Das Speicherlimit von 512 MiB für die Pinselmasken ist erreicht.");
            int depth = entry.UInt16(), compression = entry.Byte();
            if (depth != 1 && depth != 8 && depth != 16)
                throw new InvalidDataException("Nicht unterstützte Farbtiefe (" + depth + " Bit).");
            if (compression != 0 && compression != 1)
                throw new InvalidDataException("Unbekannte Komprimierung (" + compression + ").");
            byte[] alpha = ReadPixels(entry, (int)width, (int)height, depth, compression);
            state.Library.Brushes.Add(new BrushTip
            {
                Name = String.IsNullOrWhiteSpace(name) ? "Pinsel " + state.Entries.ToString("000") : name,
                Width = (int)width, Height = (int)height, Alpha = alpha, Spacing = spacing
            });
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
                        throw new InvalidDataException("Eine PackBits-Zeile ist zu kurz.");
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
                    throw new InvalidDataException("Ungültige PackBits-Lauflänge.");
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
            if (position != end) throw new InvalidDataException("Eine PackBits-Zeile ist unvollständig.");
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
                if (size < 0 || size > Remaining) throw new InvalidDataException("Die Daten enden vor der angegebenen Länge.");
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
                if (b < 0) throw new InvalidDataException("Unerwartetes Dateiende.");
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
                    if (n <= 0) throw new InvalidDataException("Unerwartetes Dateiende.");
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
            public string Key()
            {
                uint size = UInt32();
                if (size > 4096) throw new InvalidDataException("Zu langer Metadaten-Schlüssel.");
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

        // Only associate names with matching sample IDs. Preset order and sample order
        // differ in real files, and several presets can share a single bitmap.
        private sealed class DescriptorNames
        {
            private readonly Input input;
            private readonly ImportState state;
            private int values;

            internal DescriptorNames(Input input, ImportState state) { this.input = input; this.state = state; }
            internal void Read()
            {
                if (input.UInt32() != 16) throw new InvalidDataException("Unbekannte Metadatenversion.");
                Object(0, false);
            }
            private void Count(int depth)
            {
                if (depth > 48 || ++values > 1000000) throw new InvalidDataException("Zu viele verschachtelte Metadaten.");
            }
            private string Object(int depth, bool isPrimaryShape)
            {
                Count(depth);
                input.Unicode();
                string kind = input.Key();
                string name = null, id = null, primaryShape = null;
                uint count = input.UInt32();
                for (uint i = 0; i < count; i++)
                {
                    string key = input.Key(), type = input.Ascii(4);
                    string value = Value(type, depth + 1, kind == "brushPreset" && key == "Brsh");
                    if (type == "TEXT")
                    {
                        if (key == "Nm  ") name = value;
                        else if (key == "sampledData") id = value;
                    }
                    else if (key == "Brsh" && type == "Objc") primaryShape = value;
                }
                if (kind == "sampledBrush")
                {
                    Remember(state.Names, id, name);
                    return id;
                }
                if (kind == "brushPreset") Remember(state.PresetNames, primaryShape, name);
                if (isPrimaryShape && (kind == "computedBrush" || kind == "dBrush" || kind == "dTips")) state.Procedural++;
                return null;
            }
            private static void Remember(Dictionary<string, string> names, string id, string name)
            {
                if (!String.IsNullOrWhiteSpace(id) && !String.IsNullOrWhiteSpace(name) &&
                    names.Count < MaxEntries && !names.ContainsKey(id)) names.Add(id, name);
            }
            private string Value(string type, int depth, bool isPrimaryShape)
            {
                Count(depth);
                switch (type)
                {
                    case "Objc": case "GlbO": return Object(depth, isPrimaryShape);
                    case "TEXT": return input.Unicode();
                    case "VlLs":
                        uint count = input.UInt32();
                        for (uint i = 0; i < count; i++) Value(input.Ascii(4), depth + 1, false);
                        break;
                    case "bool": input.Skip(1); break;
                    case "long": input.Skip(4); break;
                    case "comp": case "doub": case "UnFl": input.Skip(8); break;
                    case "UntF": input.Skip(12); break;
                    case "enum": input.Key(); input.Key(); break;
                    case "type": case "GlbC": input.Unicode(); input.Key(); break;
                    case "tdta": case "alis": case "Pth ": input.Skip(input.UInt32()); break;
                    default: throw new InvalidDataException("Unbekannter Metadatentyp „" + type + "“.");
                }
                return null;
            }
        }
    }
}
