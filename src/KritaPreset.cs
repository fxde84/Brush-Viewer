using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace BrushViewer
{
    // KPP contains a PNG thumbnail. Only its text annotation describes the preset.
    internal static class KritaPreset
    {
        private const int MaxText = 16 * 1024 * 1024;

        internal static InvalidDataException Invalid() { return new InvalidDataException(AppText.Get("KritaInvalid")); }

        internal static XmlElement Xml(string text)
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxText };
            var doc = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(new StringReader(text), settings)) doc.Load(reader);
            if (doc.DocumentElement == null) throw Invalid();
            return doc.DocumentElement;
        }

        internal static int Number(byte[] data, int offset)
        {
            if (offset < 0 || offset > data.Length - 4) throw Invalid();
            return data[offset] << 24 | data[offset + 1] << 16 | data[offset + 2] << 8 | data[offset + 3];
        }

        internal static XmlElement Read(byte[] data)
        {
            string text = CheckPng(data, true);
            if (String.IsNullOrEmpty(text)) throw Invalid();
            // Some 5.0 writers stored raw control characters in this obsolete checksum.
            // Ignore only its CDATA, keeping PatternMD5Sum and all resource checks intact.
            const string legacy = "name=\"Texture/Pattern/PatternMD5\"";
            int key = text.IndexOf(legacy, StringComparison.Ordinal);
            if (key >= 0)
            {
                int start = text.IndexOf('>', key);
                if (start >= 0 && text.IndexOf("<![CDATA[", start, StringComparison.Ordinal) == start + 1)
                {
                    int end = text.IndexOf("]]></param>", start, StringComparison.Ordinal);
                    if (end > start) text = text.Remove(start + 1, end + 2 - start);
                }
            }
            XmlElement preset = Xml(text);
            if (preset.Name != "Preset") throw Invalid();
            return preset;
        }

        internal static string CheckPng(byte[] data, bool preset)
        {
            if (Number(data, 0) != unchecked((int)0x89504E47) || Number(data, 4) != 0x0D0A1A0A) throw Invalid();
            string text = null;
            bool pixels = false;
            for (int pos = 8; pos <= data.Length - 12; )
            {
                int size = Number(data, pos);
                if (size < 0 || size > data.Length - pos - 12) throw Invalid();
                int start = pos + 8, end = start + size;
                if (~StoredZip.UpdateCrc(UInt32.MaxValue, data, size + 4, pos + 4) != unchecked((uint)Number(data, end))) throw Invalid();
                string kind = Encoding.ASCII.GetString(data, pos + 4, 4);
                if (pos == 8 && (kind != "IHDR" || size != 13)) throw Invalid();
                if (!preset && kind == "IHDR" && (size != 13 || data[start + 8] > 8)) throw Invalid();
                if (kind == "IDAT") pixels = true;
                if (kind == "IEND")
                {
                    if (!pixels || size != 0 || end + 4 != data.Length) throw Invalid();
                    return text;
                }
                if ((kind == "tEXt" || kind == "zTXt" || kind == "iTXt") &&
                    size >= 7 && Encoding.ASCII.GetString(data, start, 7) == "preset\0")
                {
                    if (!preset || text != null) throw Invalid();
                    start += 7;
                    bool compressed = kind == "zTXt";
                    if (kind == "iTXt")
                    {
                        if (end - start < 4 || data[start] > 1) throw Invalid();
                        compressed = data[start++] == 1;
                    }
                    if (kind != "tEXt" && (start >= end || data[start++] != 0)) throw Invalid();
                    if (kind == "iTXt")
                        for (int i = 0; i < 2; i++)
                        {
                            int terminator = Array.IndexOf(data, (byte)0, start, end - start);
                            if (terminator < 0) throw Invalid();
                            start = terminator + 1;
                        }
                    Encoding encoding = kind == "iTXt" ? Encoding.UTF8 : Encoding.GetEncoding(28591);
                    if (compressed) text = encoding.GetString(Inflate(data, start, end));
                    else
                    {
                        if (end - start > MaxText) throw Invalid();
                        text = encoding.GetString(data, start, end - start);
                    }
                }
                pos = end + 4;
            }
            throw Invalid();
        }

        private static byte[] Inflate(byte[] data, int start, int end)
        {
            if (end - start < 6 || (data[start] & 15) != 8 || data[start] > 120 || (data[start + 1] & 32) != 0 ||
                ((data[start] << 8) + data[start + 1]) % 31 != 0) throw Invalid();
            using (var input = new MemoryStream(data, start + 2, end - start - 6))
            using (var zip = new DeflateStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream())
            {
                uint a = 1, b = 0;
                var buffer = new byte[16384];
                int n;
                while ((n = zip.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (output.Length + n > MaxText) throw Invalid();
                    output.Write(buffer, 0, n);
                    for (int i = 0; i < n; i++) { a = (a + buffer[i]) % 65521; b = (b + a) % 65521; }
                }
                if ((b << 16 | a) != unchecked((uint)Number(data, end - 4))) throw Invalid();
                return output.ToArray();
            }
        }
    }
}
