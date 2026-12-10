using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Xml;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BrushViewer
{
    internal sealed class ProcreateReader
    {
        private readonly ZipArchive zip;
        private readonly BrushLibrary library = new BrushLibrary();
        private long remainingBytes = BrushPack.MaxBytes;

        private ProcreateReader(ZipArchive zip) { this.zip = zip; }

        internal static BrushLibrary Read(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                var reader = new ProcreateReader(zip);
                if (String.Equals(Path.GetExtension(path), ".brushset", StringComparison.OrdinalIgnoreCase))
                {
                    var manifest = zip.GetEntry("brushset.plist");
                    if (manifest == null) throw BinaryPlist.Invalid();
                    var ids = ReadSetOrder(ReadEntry(manifest, 4 * 1024 * 1024));
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    foreach (string id in ids)
                    {
                        if (String.IsNullOrWhiteSpace(id) || id.Length > 255 || id.IndexOfAny(new[] { '/', '\\' }) >= 0 ||
                            id == "." || id == ".." || !seen.Add(id)) throw BinaryPlist.Invalid();
                        reader.ReadBrush(id + "/", id);
                    }
                }
                else reader.ReadBrush("", Path.GetFileNameWithoutExtension(path));
                return reader.library;
            }
        }

        private static List<string> ReadSetOrder(byte[] data)
        {
            if (data.Length > 0 && data[0] == (byte)'b')
            {
                var plist = new BinaryPlist(data);
                return plist.StringArray(plist.Field(plist.Root, "brushes"));
            }
            var doc = new XmlDocument { XmlResolver = null };
            using (var input = new MemoryStream(data))
            using (var xml = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null }))
                doc.Load(xml);
            var array = doc.SelectSingleNode("/plist/dict/key[.='brushes']/following-sibling::*[1][self::array]");
            if (array == null || array.ChildNodes.Count > BrushPack.MaxTips) throw BinaryPlist.Invalid();
            var ids = new List<string>();
            foreach (XmlNode item in array.SelectNodes("*"))
            {
                if (item.Name != "string") throw BinaryPlist.Invalid();
                ids.Add(item.InnerText);
            }
            return ids;
        }

        private void ReadBrush(string prefix, string fallback)
        {
            var references = new List<string>();
            var fields = Metadata(prefix);
            string title;
            if (!fields.TryGetValue("name", out title)) title = fallback;
            int before = library.Brushes.Count;
            ReadPair(prefix, title, "", fields, references);
            string second = prefix + "Sub01/";
            if (zip.GetEntry(second + "Brush.archive") != null || zip.GetEntry(second + "Shape.png") != null ||
                zip.GetEntry(second + "Grain.png") != null)
                ReadPair(second, title, AppText.Get("ProcreateSecond") + " · ", Metadata(second), references);

            if (references.Count > 0)
            {
                string preview = prefix + "QuickLook/Thumbnail.png";
                if (zip.GetEntry(preview) != null) library.PreviewPaths.Add(library.Warnings.Count, preview);
                library.Warnings.Add(AppText.Get("ProcreateReferences", title, String.Join(", ", references)));
            }
            else if (library.Brushes.Count == before)
                library.Warnings.Add(AppText.Get("ProcreateNoAssets", title));
        }

        private Dictionary<string, string> Metadata(string prefix)
        {
            var archive = zip.GetEntry(prefix + "Brush.archive");
            if (archive != null)
            {
                try { return new BinaryPlist(ReadEntry(archive, 4 * 1024 * 1024)).BrushFields(); }
                catch (InvalidDataException ex) { library.Warnings.Add(archive.FullName + " · " + ex.Message); }
            }
            return new Dictionary<string, string>();
        }

        private void ReadPair(string prefix, string title, string part, Dictionary<string, string> fields, List<string> references)
        {
            foreach (var role in new[] { "Shape", "Grain" })
            {
                string label = part + AppText.Get("Procreate" + role);
                var entry = zip.GetEntry(prefix + role + ".png");
                if (entry == null)
                {
                    string bundled;
                    if (fields.TryGetValue("bundled" + role + "Path", out bundled))
                        references.Add(label + " · " + bundled);
                    continue;
                }
                if (library.Brushes.Count >= BrushPack.MaxTips) throw new InvalidDataException(AppText.Get("LibraryCapacity"));
                using (var png = new MemoryStream(ReadEntry(entry, 4 * BrushScaling.MaxPixels + 4 * 1024 * 1024)))
                {
                    var tip = BrushPng.ReadTip(png, title + " · " + label, remainingBytes);
                    library.Brushes.Add(tip);
                    remainingBytes -= tip.Bgra.Length;
                }
            }
        }

        // WPF's PNG decoder needs a seekable stream. Bound the inflated size before allocating.
        private static byte[] ReadEntry(ZipArchiveEntry entry, long limit)
        {
            if (entry.Length > limit) throw new InvalidDataException(AppText.Get("ProcreateImageLimit"));
            var data = new byte[(int)entry.Length];
            using (var stream = entry.Open())
            {
                for (int offset = 0; offset < data.Length;)
                {
                    int count = stream.Read(data, offset, data.Length - offset);
                    if (count == 0) throw new InvalidDataException(AppText.Get("ProcreateImageLimit"));
                    offset += count;
                }
                if (stream.ReadByte() != -1) throw new InvalidDataException(AppText.Get("ProcreateImageLimit"));
            }
            return data;
        }

        internal static BitmapSource ReadPreview(string path, string preview)
        {
            using (var file = File.OpenRead(path))
            using (var archive = new ZipArchive(file, ZipArchiveMode.Read))
            {
                var entry = archive.GetEntry(preview);
                if (entry == null) throw new FileNotFoundException(preview);
                using (var png = new MemoryStream(ReadEntry(entry, 16 * 1024 * 1024)))
                    return BrushImages.Render(BrushPng.ReadTip(png, "", 32 * 1024 * 1024), 640, Colors.Black);
            }
        }
    }
}
