using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace BrushViewer
{
    public static class GimpBrushes
    {
        private const uint Magic = 0x47494D50; // GIMP
        private const int MaxAxis = 16384;
        internal const int MaxGimpAxis = 10000;
        private const int MaxGimpNameBytes = 256; // includes the terminating NUL
        private const long MaxTipPixels = 64L * 1024 * 1024;
        private const long MaxLibraryBytes = 512L * 1024 * 1024;
        private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);

        public static BrushLibrary ReadGbr(string path)
        {
            var result = new BrushLibrary();
            long remaining = MaxLibraryBytes;
            using (var file = File.OpenRead(path))
            {
                result.Brushes.Add(ReadTip(file, Path.GetFileNameWithoutExtension(path), ref remaining));
                if (file.Position < file.Length)
                    result.Warnings.Add("Nach der GBR-Pinselspitze enthält die Datei weitere Daten.");
            }
            return result;
        }

        public static BrushLibrary ReadGih(string path)
        {
            var result = new BrushLibrary();
            using (var file = File.OpenRead(path))
            {
                string libraryName = ReadHeaderLine(file);
                if (String.IsNullOrWhiteSpace(libraryName)) libraryName = Path.GetFileNameWithoutExtension(path);
                string[] fields = ReadHeaderLine(file).Split((char[])null, 2, StringSplitOptions.RemoveEmptyEntries);
                int count;
                if (fields.Length == 0 || !Int32.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out count) ||
                    count < 1 || count > 20000)
                    throw new InvalidDataException("Ungültige Spitzenanzahl im GIH-Dateikopf (erlaubt sind 1 bis 20.000).");

                // Pipe settings select which tip is painted. The file always stores the tips sequentially.
                long remaining = MaxLibraryBytes;
                for (int i = 1; i <= count; i++)
                {
                    try
                    {
                        result.Brushes.Add(ReadTip(file, libraryName + " " + i.ToString(CultureInfo.InvariantCulture), ref remaining));
                    }
                    catch (InvalidDataException ex)
                    {
                        string message = "GIH-Spitze " + i + " von " + count + " konnte nicht gelesen werden. " + ex.Message;
                        if (result.Brushes.Count == 0) throw new InvalidDataException(message, ex);
                        result.Warnings.Add(message + " Der Import endet an dieser Stelle.");
                        return result;
                    }
                }
                if (file.Position != file.Length)
                    result.Warnings.Add("Nach den " + count + " angegebenen Spitzen enthält die GIH-Datei weitere Daten.");
            }
            return result;
        }

        private static string ReadHeaderLine(Stream input)
        {
            using (var line = new MemoryStream())
            {
                while (line.Length <= 4096)
                {
                    int value = input.ReadByte();
                    if (value == '\n') return DecodeName(line.ToArray()).TrimEnd('\r');
                    if (value < 0 || value == 0) break;
                    line.WriteByte((byte)value);
                }
            }
            throw new InvalidDataException("Der zweizeilige GIH-Dateikopf ist unvollständig oder zu lang.");
        }

        private static BrushTip ReadTip(Stream input, string fallback, ref long remaining)
        {
            byte[] header = ReadBytes(input, 20);
            uint size = UInt32At(header, 0), version = UInt32At(header, 4);
            uint width = UInt32At(header, 8), height = UInt32At(header, 12), depth = UInt32At(header, 16);
            if (version < 1 || version > 3)
                throw new InvalidDataException("Unbekannte GBR-Version " + version + ".");
            int fixedSize = version == 1 ? 20 : 28;
            if (size < fixedSize || size - fixedSize > 4096)
                throw new InvalidDataException("Der GBR-Dateikopf hat eine ungültige Länge.");
            if (width == 0 || height == 0 || width > MaxAxis || height > MaxAxis || (long)width * height > MaxTipPixels)
                throw new InvalidDataException("Die Abmessungen der GBR-Pinselspitze sind ungültig oder zu groß.");
            int spacing = 25;
            if (version != 1)
            {
                byte[] extra = ReadBytes(input, 8);
                if (UInt32At(extra, 0) != Magic)
                    throw new InvalidDataException("Die GBR-Kennung GIMP fehlt.");
                uint storedSpacing = UInt32At(extra, 4);
                if (storedSpacing > Int32.MaxValue)
                    throw new InvalidDataException("Ungültiger Spitzenabstand in der GBR-Datei.");
                spacing = (int)storedSpacing;
            }
            bool cinePaint = version == 3 && depth == 18;
            if (version == 3 ? !cinePaint : depth != 1 && depth != 4)
                throw new InvalidDataException("Nicht unterstützte GBR-Pixeltiefe " + depth + " in Version " + version + ".");
            string name = DecodeName(ReadBytes(input, (int)size - fixedSize));
            int pixels = (int)(width * height);
            int decodedSize = depth == 4 ? pixels * 4 : pixels;
            if (decodedSize > remaining)
                throw new InvalidDataException("Die Spitzen überschreiten zusammen 512 MiB Bilddaten.");
            var tip = new BrushTip {
                Name = String.IsNullOrWhiteSpace(name) ? fallback : name,
                Width = (int)width, Height = (int)height, Spacing = spacing
            };
            if (cinePaint)
                tip.Alpha = ReadCinePaintMask(input, pixels);
            else if (depth == 1)
                tip.Alpha = ReadBytes(input, pixels);
            else
            {
                tip.Bgra = ReadBytes(input, decodedSize);
                SwapRedBlue(tip.Bgra, decodedSize);
            }
            remaining -= decodedSize;
            return tip;
        }

        private static string DecodeName(byte[] bytes)
        {
            int end = Array.IndexOf(bytes, (byte)0);
            if (end < 0) end = bytes.Length;
            try { return StrictUtf8.GetString(bytes, 0, end); }
            catch (DecoderFallbackException) { return Encoding.GetEncoding(1252).GetString(bytes, 0, end); }
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct FloatBits
        {
            [FieldOffset(0)] public int Bits;
            [FieldOffset(0)] public float Value;
        }

        private static byte[] ReadCinePaintMask(Stream input, int pixels)
        {
            RequireBytes(input, (long)pixels * 2);
            var mask = new byte[pixels];
            var block = new byte[Math.Min(pixels, 4096) * 2];
            for (int offset = 0; offset < pixels;)
            {
                int count = Math.Min(block.Length, (pixels - offset) * 2);
                ReadFully(input, block, count);
                for (int i = 0; i < count; i += 2)
                {
                    // CinePaint stores the upper two bytes of a big-endian IEEE single.
                    var value = new FloatBits { Bits = (block[i] << 24) | (block[i + 1] << 16) };
                    float alpha = value.Value;
                    mask[offset++] = !(alpha > 0) ? (byte)0 : alpha >= 1 ? (byte)255 : (byte)(alpha * 255 + 0.5f);
                }
            }
            return mask;
        }

        public static void WriteGbr(Stream output, BrushTip tip)
        {
            if (output == null) throw new ArgumentNullException("output");
            if (tip == null) throw new ArgumentNullException("tip");
            int depth = tip.Bgra == null ? 1 : 4;
            byte[] source = tip.Bgra ?? tip.Alpha;
            if (tip.Width < 1 || tip.Height < 1 || tip.Width > MaxGimpAxis || tip.Height > MaxGimpAxis)
                throw new InvalidDataException("GIMP unterstützt GBR-Pinselspitzen mit höchstens 10.000 Pixeln pro Seite.");
            if (source == null || source.LongLength != (long)tip.Width * tip.Height * depth)
                throw new InvalidDataException("Die Bilddaten stimmen nicht mit der Größe der Pinselspitze überein.");
            if (tip.Spacing < 0) throw new InvalidDataException("Der Spitzenabstand darf nicht negativ sein.");

            string name = String.IsNullOrWhiteSpace(tip.Name) ? "Pinsel" : tip.Name.Replace('\0', ' ');
            byte[] encoded = Encoding.UTF8.GetBytes(name);
            int nameLength = Math.Min(encoded.Length, MaxGimpNameBytes - 1);
            // GIMP includes the NUL in its limit. Keep the end on a UTF-8 character boundary.
            if (nameLength < encoded.Length)
                while ((encoded[nameLength] & 0xC0) == 0x80) nameLength--;
            byte[] header = new byte[28];
            PutUInt32(header, 0, (uint)(header.Length + nameLength + 1));
            PutUInt32(header, 4, 2);
            PutUInt32(header, 8, (uint)tip.Width);
            PutUInt32(header, 12, (uint)tip.Height);
            PutUInt32(header, 16, (uint)depth);
            PutUInt32(header, 20, Magic);
            PutUInt32(header, 24, (uint)tip.Spacing);
            output.Write(header, 0, header.Length);
            output.Write(encoded, 0, nameLength);
            output.WriteByte(0);
            if (depth == 1) { output.Write(source, 0, source.Length); return; }

            // Convert BGRA in bounded blocks, keeping the in-memory tip available to the viewer.
            byte[] block = new byte[Math.Min(source.Length, 64 * 1024)];
            for (int offset = 0; offset < source.Length; offset += block.Length)
            {
                int count = Math.Min(block.Length, source.Length - offset);
                Buffer.BlockCopy(source, offset, block, 0, count);
                SwapRedBlue(block, count);
                output.Write(block, 0, count);
            }
        }

        private static void SwapRedBlue(byte[] bytes, int count)
        {
            for (int i = 0; i < count; i += 4)
            {
                byte red = bytes[i];
                bytes[i] = bytes[i + 2];
                bytes[i + 2] = red;
            }
        }

        private static uint UInt32At(byte[] buffer, int i)
        {
            return ((uint)buffer[i] << 24) | ((uint)buffer[i + 1] << 16) |
                   ((uint)buffer[i + 2] << 8) | buffer[i + 3];
        }

        private static void PutUInt32(byte[] buffer, int i, uint value)
        {
            buffer[i] = (byte)(value >> 24);
            buffer[i + 1] = (byte)(value >> 16);
            buffer[i + 2] = (byte)(value >> 8);
            buffer[i + 3] = (byte)value;
        }

        private static void RequireBytes(Stream input, long count)
        {
            if (count > input.Length - input.Position)
                throw new InvalidDataException("Die GBR-Daten enden vor der angegebenen Länge.");
        }

        private static byte[] ReadBytes(Stream input, int count)
        {
            RequireBytes(input, count);
            byte[] buffer = new byte[count];
            ReadFully(input, buffer, count);
            return buffer;
        }

        private static void ReadFully(Stream input, byte[] buffer, int count)
        {
            int offset = 0;
            while (offset < count)
            {
                int read = input.Read(buffer, offset, count - offset);
                if (read == 0) throw new InvalidDataException("Unerwartetes Dateiende in der GBR-Pinselspitze.");
                offset += read;
            }
        }
    }
}
