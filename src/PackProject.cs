using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;

namespace BrushViewer
{
    internal sealed class PackProject
    {
        internal const string Extension = ".fxbrushpack";
        internal const string Filter = "FX Brush Pack-Projekt (*" + Extension + ")|*" + Extension;
        private const long MaxManifestBytes = 32L * 1024 * 1024;
        private const int Version = 1;
        private static readonly DataContractJsonSerializer Serializer =
            new DataContractJsonSerializer(typeof(Manifest), new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = 300000 });

        [DataContract]
        private sealed class Manifest
        {
            [DataMember(IsRequired = true)] public int Version;
            [DataMember(IsRequired = true)] public string Name;
            [DataMember(IsRequired = true)] public string Resolution;
            [DataMember(IsRequired = true)] public int FormatIndex;
            [DataMember(IsRequired = true)] public TipRecord[] Tips;
        }

        [DataContract]
        private sealed class TipRecord
        {
            [DataMember(IsRequired = true)] public string Name;
            [DataMember(IsRequired = true)] public string Source;
            [DataMember(IsRequired = true)] public string Key;
            [DataMember(IsRequired = true)] public int Width, Height, Spacing;
            [DataMember(IsRequired = true)] public bool Color;
        }

        internal readonly string Name, Resolution;
        internal readonly int FormatIndex;
        internal readonly PackItem[] Items;

        internal PackProject(BrushPack pack) : this(pack.Name, pack.Resolution, pack.FormatIndex, pack.Items.ToArray()) { }

        private PackProject(string name, string resolution, int formatIndex, PackItem[] items)
        {
            Name = name;
            Resolution = resolution;
            FormatIndex = formatIndex;
            Items = items;
        }

        private static string TipPath(int index)
        {
            return "tips/" + (index + 1).ToString("D5", CultureInfo.InvariantCulture) + ".bin";
        }

        internal void Save(string path, bool overwrite, CancellationToken cancellation, IProgress<int> progress)
        {
            var manifest = new Manifest
            {
                Version = Version, Name = Name, Resolution = Resolution, FormatIndex = FormatIndex,
                Tips = Items.Select(item => new TipRecord
                {
                    Name = item.Name, Source = item.Source, Key = item.Key, Width = item.Tip.Width,
                    Height = item.Tip.Height, Spacing = item.Tip.Spacing, Color = item.Tip.Bgra != null
                }).ToArray()
            };

            BrushImages.SaveOutput(path, overwrite, output =>
            {
                using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true))
                using (var metadata = new MemoryStream())
                {
                    cancellation.ThrowIfCancellationRequested();
                    Serializer.WriteObject(metadata, manifest);
                    if (metadata.Length > MaxManifestBytes) throw new InvalidDataException("Die Projektdaten sind zu groß.");
                    metadata.Position = 0;
                    using (var entry = zip.CreateEntry("manifest.json").Open()) metadata.CopyTo(entry);

                    for (int i = 0; i < Items.Length; i++)
                    {
                        byte[] pixels = Items[i].Tip.Bgra ?? Items[i].Tip.Alpha;
                        using (var entry = zip.CreateEntry(TipPath(i), CompressionLevel.Fastest).Open())
                        {
                            for (int offset = 0; offset < pixels.Length; offset += 65536)
                            {
                                cancellation.ThrowIfCancellationRequested();
                                entry.Write(pixels, offset, Math.Min(pixels.Length - offset, 65536));
                            }
                        }
                        if (progress != null) progress.Report(i + 1);
                    }
                }
                cancellation.ThrowIfCancellationRequested();
            });
        }

        internal static PackProject Read(string path, CancellationToken cancellation)
        {
            using (var file = File.OpenRead(path))
            using (var zip = new ZipArchive(file, ZipArchiveMode.Read))
            {
                if (file.Length > BrushPack.MaxBytes + 2 * MaxManifestBytes ||
                    zip.Entries.Count == 0 || zip.Entries.Count > BrushPack.MaxTips + 1)
                    throw new InvalidDataException("Das Brush Pack-Projekt ist zu groß oder leer.");
                var byPath = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
                foreach (var entry in zip.Entries)
                {
                    if (byPath.ContainsKey(entry.FullName)) throw new InvalidDataException("Das Projekt enthält doppelte Dateieinträge.");
                    byPath.Add(entry.FullName, entry);
                }
                ZipArchiveEntry manifestEntry;
                if (!byPath.TryGetValue("manifest.json", out manifestEntry) || manifestEntry.Length > MaxManifestBytes)
                    throw new InvalidDataException("Die Projektbeschreibung fehlt oder ist zu groß.");
                Manifest manifest;
                using (var stream = manifestEntry.Open())
                using (var metadata = new MemoryStream())
                {
                    var buffer = new byte[65536];
                    int count;
                    while ((count = stream.Read(buffer, 0, buffer.Length)) != 0)
                    {
                        cancellation.ThrowIfCancellationRequested();
                        if (metadata.Length + count > MaxManifestBytes)
                            throw new InvalidDataException("Die Projektbeschreibung ist zu groß.");
                        metadata.Write(buffer, 0, count);
                    }
                    metadata.Position = 0;
                    manifest = (Manifest)Serializer.ReadObject(metadata);
                }
                if (manifest == null || manifest.Version != Version)
                    throw new InvalidDataException("Diese Brush Pack-Projektversion wird nicht unterstützt.");
                if (manifest.Tips == null || manifest.Tips.Length > BrushPack.MaxTips ||
                    manifest.Tips.Length != byPath.Count - 1 || manifest.Name == null || manifest.Name.Length > 100 ||
                    manifest.Resolution == null || manifest.Resolution.Length > 12 ||
                    manifest.FormatIndex < 0 || manifest.FormatIndex >= 8)
                    throw new InvalidDataException("Die Projektbeschreibung enthält ungültige Pack-Einstellungen.");

                var items = new PackItem[manifest.Tips.Length];
                var keys = new HashSet<string>(StringComparer.Ordinal);
                long remaining = BrushPack.MaxBytes;
                for (int i = 0; i < items.Length; i++)
                {
                    cancellation.ThrowIfCancellationRequested();
                    TipRecord record = manifest.Tips[i];
                    if (record == null || record.Name == null || String.IsNullOrEmpty(record.Source) ||
                        record.Source.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 ||
                        record.Key == null || record.Key.Length != 44 || !keys.Add(record.Key) ||
                        record.Width < 1 || record.Width > BrushScaling.MaxEdge ||
                        record.Height < 1 || record.Height > BrushScaling.MaxEdge || record.Spacing < 0)
                        throw new InvalidDataException("Die Metadaten einer Projektspitze sind ungültig.");

                    long pixels = (long)record.Width * record.Height;
                    long bytes = pixels * (record.Color ? 4 : 1);
                    ZipArchiveEntry tipEntry;
                    if (pixels > BrushScaling.MaxPixels || bytes > remaining ||
                        !byPath.TryGetValue(TipPath(i), out tipEntry) || tipEntry.Length != bytes)
                        throw new InvalidDataException("Die Pixeldaten einer Projektspitze fehlen oder haben eine ungültige Größe.");

                    var data = new byte[(int)bytes];
                    using (var stream = tipEntry.Open())
                    {
                        for (int offset = 0; offset < data.Length;)
                        {
                            cancellation.ThrowIfCancellationRequested();
                            int count = stream.Read(data, offset, Math.Min(data.Length - offset, 65536));
                            if (count == 0) throw new EndOfStreamException("Die Pixeldaten einer Projektspitze sind unvollständig.");
                            offset += count;
                        }
                        if (stream.ReadByte() != -1) throw new InvalidDataException("Die Projektspitze enthält überzählige Pixeldaten.");
                    }
                    remaining -= bytes;
                    var tip = new BrushTip { Name = record.Name, Width = record.Width, Height = record.Height, Spacing = record.Spacing };
                    if (record.Color) tip.Bgra = data;
                    else tip.Alpha = data;
                    items[i] = new PackItem(tip, record.Source, record.Key);
                }
                return new PackProject(manifest.Name, manifest.Resolution, manifest.FormatIndex, items);
            }
        }
    }
}
