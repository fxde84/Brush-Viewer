using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml;

namespace BrushViewer
{
    internal sealed class KritaBundle
    {
        private const string Manifest = "META-INF/manifest.xml";
        private const string Namespace = "urn:oasis:names:tc:opendocument:xmlns:manifest:1.0";
        private readonly Dictionary<ZipArchiveEntry, uint> checksums;
        private readonly ILookup<string, ZipArchiveEntry> entries;
        private readonly Dictionary<string, string> declared = new Dictionary<string, string>(StringComparer.Ordinal);
        internal readonly List<string> Presets = new List<string>();
        private long remaining = BrushPack.MaxBytes;

        internal KritaBundle(Stream stream, ZipArchive zip)
        {
            if (zip.Entries.Count > BrushPack.MaxTips) throw KritaPreset.Invalid();
            checksums = ZipChecksums.Read(stream, zip);
            entries = zip.Entries.ToLookup(e => e.FullName, StringComparer.Ordinal);
            var xml = KritaPreset.Xml(Encoding.UTF8.GetString(Read(Manifest, 4 * 1024 * 1024)).TrimStart('\uFEFF'));
            if (xml.LocalName != "manifest" || xml.NamespaceURI != Namespace) throw KritaPreset.Invalid();
            foreach (XmlNode node in xml.ChildNodes)
            {
                var item = node as XmlElement;
                if (item == null || item.LocalName != "file-entry" || item.NamespaceURI != Namespace) continue;
                string path = item.GetAttribute("full-path", Namespace);
                if (!Safe(path)) continue;
                string hash = item.GetAttribute("md5sum", Namespace);
                string prior;
                if (declared.TryGetValue(path, out prior))
                {
                    if (!String.Equals(prior, hash, StringComparison.OrdinalIgnoreCase)) declared[path] = null;
                    continue;
                }
                declared.Add(path, hash);
                if (IsPreset(path)) Presets.Add(path);
            }
            // Some archives contain a KPP that was left out of the manifest.
            foreach (var group in entries)
                if (Safe(group.Key) && IsPreset(group.Key) && !Listed(group.Key)) Presets.Add(group.Key);
            if (Presets.Count == 0 || Presets.Count > BrushPack.MaxTips) throw KritaPreset.Invalid();
        }

        private static bool IsPreset(string path)
        {
            return path.StartsWith("paintoppresets/", StringComparison.Ordinal) && path.EndsWith(".kpp", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool Safe(string path)
        {
            return !String.IsNullOrEmpty(path) && path.Length <= 1024 && path.Split('/').All(p =>
                p.Length != 0 && p != "." && p != ".." && p.IndexOfAny(Path.GetInvalidFileNameChars()) < 0);
        }

        internal bool Listed(string path) { return declared.ContainsKey(path); }

        internal byte[] Read(string path, int limit)
        {
            var group = entries[path];
            if (group.Count() != 1) throw KritaPreset.Invalid();
            var entry = group.First();
            if (entry.Length > limit || entry.Length > remaining) throw KritaPreset.Invalid();
            remaining -= entry.Length;
            byte[] data = new byte[(int)entry.Length];
            using (var input = entry.Open())
            {
                for (int offset = 0; offset < data.Length; )
                {
                    int n = input.Read(data, offset, data.Length - offset);
                    if (n <= 0) throw KritaPreset.Invalid();
                    offset += n;
                }
                if (input.ReadByte() != -1) throw KritaPreset.Invalid();
            }
            if (~StoredZip.UpdateCrc(UInt32.MaxValue, data, data.Length) != checksums[entry]) throw KritaPreset.Invalid();
            string expected;
            if (declared.TryGetValue(path, out expected)) Verify(data, expected);
            return data;
        }

        internal static void Verify(byte[] data, string expected)
        {
            if (expected == "") return;
            if (expected == null || expected.Length != 32) throw KritaPreset.Invalid();
            // The Krita format uses MD5 as a resource identifier.
            using (var hash = MD5.Create())
                if (!String.Equals(BitConverter.ToString(hash.ComputeHash(data)).Replace("-", ""), expected, StringComparison.OrdinalIgnoreCase))
                    throw KritaPreset.Invalid();
        }

        internal string Find(string folder, string name, string hash, out string problem)
        {
            problem = "KritaLink";
            string path = name.StartsWith(folder + "/", StringComparison.Ordinal) ? name : folder + "/" + name;
            if (Safe(name) && name.Contains("/") && Listed(path)) return path;
            if (hash.Length == 0 && (!Safe(name) || name.Contains("/"))) return null;
            string[] matches = declared.Where(p => p.Key.StartsWith(folder + "/", StringComparison.Ordinal) &&
                (hash.Length > 0 ? String.Equals(hash, p.Value, StringComparison.OrdinalIgnoreCase) :
                    p.Key.EndsWith("/" + name, StringComparison.Ordinal))).Select(p => p.Key).Take(2).ToArray();
            if (matches.Length > 1) problem = "KritaAmbiguous";
            return matches.Length == 1 ? matches[0] : null;
        }
    }
}
