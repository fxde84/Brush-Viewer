using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Xml;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BrushViewer
{
    internal sealed class ProcreateReader
    {
        private readonly ZipArchive zip;
        private readonly ProcreateLibrary library = new ProcreateLibrary();
        private long remainingBytes = BrushPack.MaxBytes;

        private ProcreateReader(ZipArchive zip) { this.zip = zip; }

        internal static BrushLibrary Read(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                var reader = new ProcreateReader(zip);
                reader.library.Path = Path.GetFullPath(path);
                reader.library.Fingerprint = Fingerprint(stream);
                if (String.Equals(Path.GetExtension(path), ".brushset", StringComparison.OrdinalIgnoreCase))
                {
                    var manifest = zip.GetEntry("brushset.plist");
                    if (manifest == null) throw BinaryPlist.Invalid();
                    string setName;
                    var ids = ReadSetOrder(ReadEntry(manifest, 4 * 1024 * 1024), out setName);
                    reader.library.SetName = setName ?? Path.GetFileNameWithoutExtension(path);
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

        internal static string Fingerprint(Stream stream)
        {
            stream.Position = 0;
            using (var hash = SHA256.Create()) return Convert.ToBase64String(hash.ComputeHash(stream));
        }

        private static List<string> ReadSetOrder(byte[] data, out string name)
        {
            if (data.Length > 0 && data[0] == (byte)'b')
            {
                var plist = new BinaryPlist(data);
                return plist.SetOrder(out name);
            }
            var doc = new XmlDocument { XmlResolver = null };
            using (var input = new MemoryStream(data))
            using (var xml = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null }))
                doc.Load(xml);
            var title = doc.SelectSingleNode("/plist/dict/key[.='name']/following-sibling::*[1][self::string]");
            name = title == null ? null : title.InnerText;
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
            var brush = new ProcreateBrush { Library = library, Prefix = prefix };
            library.Presets.Add(brush);
            var fields = Metadata(prefix, brush);
            string title;
            brush.HasStoredName = fields.TryGetValue("name", out title);
            brush.Name = title = brush.HasStoredName ? title : fallback;
            var thumbnail = zip.GetEntry(prefix + "QuickLook/Thumbnail.png");
            if (thumbnail != null)
            {
                try
                {
                    brush.Preview = PreviewImage(thumbnail, 280);
                    long bytes = (long)brush.Preview.PixelWidth * brush.Preview.PixelHeight * 4;
                    if (bytes > remainingBytes) throw new InvalidDataException(AppText.Get("LibraryCapacity"));
                    library.PreviewBytes += bytes;
                    remainingBytes -= bytes;
                }
                catch (Exception ex)
                {
                    if (!ImageError(ex)) throw;
                    brush.Preview = null;
                    library.Warnings.Add(title + " · " + ex.Message);
                }
            }
            int before = library.Brushes.Count;
            ReadPair(prefix, brush, false, fields, references);
            string second = prefix + "Sub01/";
            if (zip.GetEntry(second + "Brush.archive") != null || zip.GetEntry(second + "Shape.png") != null ||
                zip.GetEntry(second + "Grain.png") != null)
                ReadPair(second, brush, true, Metadata(second, brush), references);

            if (references.Count > 0)
            {
                string preview = prefix + "QuickLook/Thumbnail.png";
                if (zip.GetEntry(preview) != null) library.PreviewPaths.Add(library.Warnings.Count, preview);
                library.Warnings.Add(AppText.Get("ProcreateReferences", title, String.Join(", ", references)));
            }
            else if (library.Brushes.Count == before)
                library.Warnings.Add(AppText.Get("ProcreateNoAssets", title));
        }

        private Dictionary<string, string> Metadata(string prefix, ProcreateBrush brush)
        {
            var archive = zip.GetEntry(prefix + "Brush.archive");
            if (archive != null)
            {
                try { return new BinaryPlist(ReadEntry(archive, 4 * 1024 * 1024)).BrushFields(); }
                catch (InvalidDataException ex) { brush.ExportError = archive.FullName + " · " + ex.Message; }
            }
            else
            {
                brush.ExportError = AppText.Get("PcMissingArchive", prefix + "Brush.archive");
            }
            return new Dictionary<string, string>();
        }

        private void ReadPair(string prefix, ProcreateBrush brush, bool second, Dictionary<string, string> fields, List<string> references)
        {
            foreach (var role in new[] { "Shape", "Grain" })
            {
                var resource = new ProcreateResource { Role = role, Second = second };
                brush.Resources.Add(resource);
                string label = resource.Label;
                var entry = zip.GetEntry(prefix + role + ".png");
                if (entry == null)
                {
                    string bundled;
                    if (fields.TryGetValue("bundled" + role + "Path", out bundled))
                    {
                        resource.Reference = bundled;
                        references.Add(label + " · " + bundled);
                    }
                    continue;
                }
                if (library.Brushes.Count >= BrushPack.MaxTips) throw new InvalidDataException(AppText.Get("LibraryCapacity"));
                try
                {
                    using (var png = new MemoryStream(ReadEntry(entry, 4 * BrushScaling.MaxPixels + 4 * 1024 * 1024)))
                        resource.Tip = BrushPng.ReadTip(png, brush.Name + " · " + label, remainingBytes);
                    library.Brushes.Add(resource.Tip);
                    remainingBytes -= resource.Tip.Bgra.Length;
                }
                catch (Exception ex)
                {
                    if (!ImageError(ex)) throw;
                    resource.Error = ex.Message;
                    library.Warnings.Add(brush.Name + " · " + entry.FullName + " · " + ex.Message);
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

        private static bool ImageError(Exception ex)
        {
            return ex is IOException || ex is InvalidDataException || ex is NotSupportedException || ex is FormatException ||
                ex is System.Runtime.InteropServices.COMException;
        }

        private static BitmapSource PreviewImage(ZipArchiveEntry entry, int edge)
        {
            using (var png = new MemoryStream(ReadEntry(entry, 16 * 1024 * 1024)))
                return BrushImages.Render(BrushPng.ReadTip(png, "", 32 * 1024 * 1024), edge, Colors.Black);
        }

        internal static BitmapSource ReadPreview(string path, string preview)
        {
            using (var file = File.OpenRead(path))
            using (var archive = new ZipArchive(file, ZipArchiveMode.Read))
            {
                var entry = archive.GetEntry(preview);
                if (entry == null) throw new FileNotFoundException(preview);
                return PreviewImage(entry, 640);
            }
        }
    }
}
