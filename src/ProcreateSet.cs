using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;

namespace BrushViewer
{
    internal static class ProcreateSet
    {
        // Finish reading every selected original before asking for a destination.
        internal static string Prepare(ProcreateBrush[] brushes, string name)
        {
            if (brushes.Length == 0 || brushes.Length > BrushPack.MaxTips || String.IsNullOrWhiteSpace(name))
                throw new InvalidDataException(AppText.Get("PcSelection"));
            var errors = brushes.Where(brush => brush.ExportError != null)
                .Select(brush => Describe(brush) + " · " + brush.ExportError).ToList();
            var folders = new Dictionary<ProcreateBrush, string>();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var brush in brushes)
            {
                string folder = brush.Prefix.TrimEnd('/');
                if (folder.Length == 0 && !brush.HasStoredName) folder = brush.Name;
                if (folder.Length == 0 || folder.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                    String.Equals(folder, "brushset.plist", StringComparison.OrdinalIgnoreCase) || !used.Add(folder))
                {
                    do { folder = Guid.NewGuid().ToString("D").ToUpperInvariant(); } while (!used.Add(folder));
                }
                folders.Add(brush, folder);
            }

            return BrushImages.WriteTemporary(Path.GetTempPath(), output =>
            {
                using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true))
                {
                    long remaining = BrushPack.MaxBytes;
                    foreach (var source in brushes.Where(b => b.ExportError == null).GroupBy(b => b.Library))
                    {
                        try
                        {
                            using (var file = File.OpenRead(source.Key.Path))
                            {
                                if (ProcreateReader.Fingerprint(file) != source.Key.Fingerprint)
                                    throw new IOException(AppText.Get("PcSourceChanged"));
                                file.Position = 0;
                                using (var original = new ZipArchive(file, ZipArchiveMode.Read))
                                {
                                    // Index once for large sets. Single .brush files start at the ZIP root.
                                    var checksums = ZipChecksums.Read(file, original);
                                    bool single = source.First().Prefix.Length == 0;
                                    var byBrush = original.Entries.ToLookup(e => single ? "" : TopFolder(e.FullName), StringComparer.Ordinal);
                                    foreach (var brush in source)
                                    {
                                        try { CopyBrush(byBrush[brush.Prefix], brush.Prefix, folders[brush], zip, checksums, ref remaining); }
                                        catch (Exception ex)
                                        {
                                            if (!ArchiveError(ex)) throw;
                                            errors.Add(Describe(brush) + " · " + ex.Message);
                                        }
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            if (!ArchiveError(ex)) throw;
                            foreach (var brush in source) errors.Add(Describe(brush) + " · " + ex.Message);
                        }
                    }
                    if (errors.Count > 0) throw new InvalidDataException(String.Join(Environment.NewLine, errors));
                    WriteManifest(zip, name.Trim(), brushes.Select(b => folders[b]));
                }
            });
        }

        private static bool ArchiveError(Exception ex)
        {
            return ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is NotSupportedException;
        }

        private static string Describe(ProcreateBrush brush)
        {
            return brush.Name + " (" + brush.Source + ")";
        }

        private static string TopFolder(string path)
        {
            int slash = path.IndexOf('/');
            return slash < 0 ? "" : path.Substring(0, slash + 1);
        }

        private static void CopyBrush(IEnumerable<ZipArchiveEntry> entries, string prefix, string folder, ZipArchive output,
            Dictionary<ZipArchiveEntry, uint> checksums, ref long remaining)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            byte[] buffer = new byte[81920];
            foreach (var entry in entries)
            {
                string path = entry.FullName.Substring(prefix.Length);
                if (path.Length == 0) continue;
                string[] parts = path.TrimEnd('/').Split('/');
                if (path.IndexOfAny(new[] { '\\', ':', '\0' }) >= 0 ||
                    parts.Any(part => part.Length == 0 || part == "." || part == "..") || !names.Add(path))
                    throw new InvalidDataException(AppText.Get("PcArchivePath", path));
                if (entry.Length > remaining) throw new InvalidDataException(AppText.Get("PackCapacity"));
                using (var input = entry.Open())
                using (var target = output.CreateEntry(folder + "/" + path, CompressionLevel.Fastest).Open())
                {
                    long copied = 0;
                    uint crc = UInt32.MaxValue;
                    int count;
                    while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        copied += count;
                        if (copied > entry.Length) throw new InvalidDataException(AppText.Get("PcIncomplete", path));
                        crc = StoredZip.UpdateCrc(crc, buffer, count);
                        target.Write(buffer, 0, count);
                    }
                    if (copied != entry.Length || ~crc != checksums[entry]) throw new InvalidDataException(AppText.Get("PcIncomplete", path));
                    remaining -= copied;
                }
            }
            if (!names.Contains("Brush.archive")) throw new InvalidDataException(AppText.Get("PcMissingArchive", "Brush.archive"));
        }

        private static void WriteManifest(ZipArchive output, string name, IEnumerable<string> folders)
        {
            using (var stream = output.CreateEntry("brushset.plist").Open())
            using (var xml = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true }))
            {
                xml.WriteStartDocument();
                xml.WriteDocType("plist", "-//Apple//DTD PLIST 1.0//EN", "http://www.apple.com/DTDs/PropertyList-1.0.dtd", null);
                xml.WriteStartElement("plist");
                xml.WriteAttributeString("version", "1.0");
                xml.WriteStartElement("dict");
                xml.WriteElementString("key", "name");
                xml.WriteElementString("string", name);
                xml.WriteElementString("key", "brushes");
                xml.WriteStartElement("array");
                foreach (string folder in folders) xml.WriteElementString("string", folder);
                xml.WriteEndElement();
                xml.WriteEndElement();
                xml.WriteEndElement();
            }
        }
    }
}
