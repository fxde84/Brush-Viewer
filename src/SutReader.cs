using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BrushViewer
{
    internal sealed class SutLibrary : BrushLibrary
    {
        public SutBrush Preset { get; internal set; }
        internal long PreviewBytes;
    }

    internal sealed class SutBrush : PresetCard
    {
        internal string Path, Hash, Key, PreviewKind;
        public override string SourcePath { get { return Path; } }
        internal override string Fingerprint { get { return Hash; } }
        internal override string Identity { get { return Key; } }
        public override bool CanJoinSet { get { return false; } }
        public List<SutResource> Resources { get; private set; }
        public string Notes
        {
            get
            {
                string text = AppText.Get(PreviewKind ?? "SutNoPreview");
                if (!Resources.Any(r => r.Embedded && !r.Texture)) text += " · " + AppText.Get("SutNoTip");
                return text;
            }
        }

        internal SutBrush() { Resources = new List<SutResource>(); }
    }

    internal sealed class SutResource : PresetResource
    {
        internal bool Texture;
        internal string Path, Title, Problem;
        internal int Index;
        public string Label
        {
            get
            {
                string role = AppText.Get(Texture ? "SutTexture" : "SutTip", Index);
                return String.IsNullOrEmpty(Title) ? role : role + " · " + Title;
            }
        }
        public string Detail
        {
            get
            {
                if (Embedded) return Tip.Width + " × " + Tip.Height + " px";
                return AppText.Get(Problem ?? "SutReference") + (String.IsNullOrEmpty(Path) ? "" : " · " + Path);
            }
        }
    }

    internal static class SutReader
    {
        private const int MiB = 1024 * 1024;
        private const int MaxResources = 1024;

        internal static BrushLibrary Read(string path)
        {
            var preset = new SutBrush { Path = Path.GetFullPath(path) };
            var library = new SutLibrary { Preset = preset };
            using (var file = File.OpenRead(path))
            {
                if (file.Length < 100 || file.Length > BrushPack.MaxBytes) throw SutDatabase.Invalid();
                preset.Hash = BrushFiles.Fingerprint(file);
                using (var db = new SutDatabase(path))
                {
                    db.Query("PRAGMA trusted_schema=OFF");
                    db.Next();
                    db.Query("SELECT name FROM sqlite_master WHERE type='table' AND sql LIKE 'CREATE TABLE %' LIMIT 100");
                    var tables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    while (db.Next()) tables.Add(db.Text("name"));
                    if (!tables.Contains("Node") || !tables.Contains("Variant")) throw SutDatabase.Invalid();
                    db.Query("SELECT * FROM Node LIMIT 2");
                    if (!db.Next()) throw SutDatabase.Invalid();
                    preset.Name = db.Text("NodeName");
                    if (String.IsNullOrWhiteSpace(preset.Name)) preset.Name = Path.GetFileNameWithoutExtension(path);
                    var uuid = db.Blob("NodeUuid", 64);
                    preset.Key = "sut/" + (uuid != null && uuid.Length == 16 && uuid.Any(b => b != 0) ? Convert.ToBase64String(uuid) : preset.Hash);
                    string active = db.Text("NodeVariantID");
                    Preview(library, db.Blob("NodeCustomIcon", 16 * MiB), "SutIcon");
                    if (db.Next() || String.IsNullOrEmpty(active)) throw SutDatabase.Invalid();

                    db.Query("SELECT * FROM Variant LIMIT 33");
                    int rows = 0;
                    bool found = false;
                    while (db.Next())
                    {
                        if (++rows > 32) throw SutDatabase.Invalid();
                        if (db.Text("VariantID") != active) continue;
                        if (found) throw SutDatabase.Invalid();
                        found = true;
                        if (db.Text("BrushUsePatternImage") != "0")
                            ReadReferences(preset, db.Blob("BrushPatternImageArray", 4 * MiB), false);
                        byte[] texture = db.Blob("TextureImage", MiB);
                        if (texture != null) ReadReferences(preset, texture, true);
                        else
                        {
                            string reference = db.Text("TextureImage");
                            if (!String.IsNullOrWhiteSpace(reference))
                                preset.Resources.Add(new SutResource { Texture = true, Path = reference, Index = 1 });
                        }
                    }
                    if (!found) library.Warnings.Add(AppText.Get("SutVariant"));
                    if (tables.Contains("MaterialFile") && preset.Resources.Count != 0) ReadMaterials(db, library);
                }
            }
            foreach (var resource in preset.Resources)
            {
                if (resource.Embedded) library.Brushes.Add(resource.Tip);
                else library.Warnings.Add(resource.Label + " · " + resource.Detail);
            }
            if (!preset.Resources.Any(r => r.Embedded && !r.Texture)) library.Warnings.Add(AppText.Get("SutNoTip"));
            return library;
        }

        // Array and record lengths are big-endian byte counts, strings are UTF-16LE.
        private static void ReadReferences(SutBrush brush, byte[] bytes, bool texture)
        {
            if (bytes == null) return;
            try
            {
                bool array = SutLayer.Number(bytes, 0) == 8;
                if (!array && !texture) throw SutDatabase.Invalid();
                int count = array ? SutLayer.Number(bytes, 4) : 1;
                if (count < 0 || count > MaxResources) throw SutDatabase.Invalid();
                int pos = array ? 8 : 0;
                for (int i = 0; i < count; i++)
                {
                    int size = SutLayer.Number(bytes, pos);
                    if (size < 8 || size > bytes.Length - pos) throw SutDatabase.Invalid();
                    int end = pos + size;
                    pos += 4;
                    string path = ReadString(bytes, ref pos, end);
                    string name = null;
                    if (end - pos >= 8)
                    {
                        pos += 4;
                        name = ReadString(bytes, ref pos, end);
                    }
                    brush.Resources.Add(new SutResource { Path = path, Title = name, Index = i + 1, Texture = texture });
                    pos = end;
                }
            }
            catch (InvalidDataException)
            {
                brush.Resources.Add(new SutResource { Problem = "SutInvalid", Texture = texture, Index = brush.Resources.Count + 1 });
            }
        }

        private static string ReadString(byte[] data, ref int pos, int end)
        {
            int length = SutLayer.Number(data, pos);
            pos += 4;
            if (length < 0 || length > 16384 || length > end - pos || length % 2 != 0) throw SutDatabase.Invalid();
            string value = Encoding.Unicode.GetString(data, pos, length).TrimEnd('\0');
            pos += length;
            return value;
        }

        private static void ReadMaterials(SutDatabase db, SutLibrary library)
        {
            var matches = library.Preset.Resources.Where(r => !String.IsNullOrEmpty(r.Path)).ToLookup(r => r.Path);
            var ids = new Dictionary<string, long>(StringComparer.Ordinal);
            db.Query("SELECT rowid AS id, OriginalPath FROM MaterialFile LIMIT 2049");
            int rows = 0;
            while (db.Next())
            {
                if (++rows > 2048) throw SutDatabase.Invalid();
                string path = db.Text("OriginalPath");
                if (String.IsNullOrEmpty(path) || !matches.Contains(path)) continue;
                long id;
                if (!Int64.TryParse(db.Text("id"), out id) || id <= 0 || ids.ContainsKey(path)) id = 0;
                ids[path] = id;
            }
            long budget = BrushPack.MaxBytes;
            foreach (var group in matches)
            {
                long id;
                if (!ids.TryGetValue(group.Key, out id)) continue;
                try
                {
                    if (id == 0) throw SutDatabase.Invalid();
                    db.Query("SELECT FileData FROM MaterialFile WHERE rowid=" + id.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    if (!db.Next()) throw SutDatabase.Invalid();
                    byte[] data = db.Blob("FileData", 128 * MiB);
                    if (data == null) throw SutDatabase.Invalid();
                    byte[] layer = Unpack(data, group.Key, library);
                    var original = SutLayer.Read(layer, "", budget - library.PreviewBytes);
                    foreach (var resource in group)
                    {
                        budget -= original.Bgra.LongLength;
                        if (budget < library.PreviewBytes) throw new IOException(AppText.Get("LibraryCapacity"));
                        resource.Tip = new BrushTip { Name = library.Preset.Name + " · " + resource.Label,
                            Width = original.Width, Height = original.Height, Bgra = original.Bgra };
                    }
                }
                catch (InvalidDataException)
                {
                    foreach (var resource in group) resource.Problem = "SutLayer";
                }
            }
        }

        // Read regular files in memory only. Neither external references nor tar paths
        // are used as file system paths, even when a material is missing.
        private static byte[] Unpack(byte[] tar, string reference, SutLibrary library)
        {
            int split = reference.LastIndexOf(":data:", StringComparison.Ordinal);
            string expected = split < 0 ? null : "data/" + reference.Substring(split + 6);
            byte[] layer = null;
            for (int pos = 0; pos <= tar.Length - 512 && tar[pos] != 0; )
            {
                string name = Encoding.UTF8.GetString(tar, pos, 100).TrimEnd('\0');
                int size = 0;
                for (int j = 124; j < 136; j++)
                {
                    int c = tar[pos + j];
                    if (c == 0 || c == 32) continue;
                    if (c < 48 || c > 55 || size > tar.Length / 8) throw SutDatabase.Invalid();
                    size = size * 8 + c - 48;
                }
                if (size > tar.Length - pos - 512) throw SutDatabase.Invalid();
                if (tar[pos + 156] == 48 || tar[pos + 156] == 0)
                {
                    bool preview = name == "thumbnail/thumbnail.png" && library.Preset.Preview == null && size <= 16 * MiB;
                    if (preview || name == expected)
                    {
                        byte[] entry = new byte[size];
                        Buffer.BlockCopy(tar, pos + 512, entry, 0, size);
                        if (preview) Preview(library, entry, "SutThumbnail");
                        else if (layer == null) layer = entry;
                        else throw SutDatabase.Invalid();
                    }
                }
                pos += 512 + ((size + 511) / 512) * 512;
            }
            if (layer == null) throw SutDatabase.Invalid();
            return layer;
        }

        private static void Preview(SutLibrary library, byte[] data, string kind)
        {
            if (data == null || data.Length < 8 || data[0] != 137 || data[1] != 80) return;
            try
            {
                using (var stream = new MemoryStream(data))
                {
                    BitmapSource preview = BrushImages.Render(BrushPng.ReadTip(stream, "", 32 * MiB), 280, Colors.Black);
                    library.Preset.Preview = preview;
                    library.Preset.PreviewKind = kind;
                    library.PreviewBytes = preview.PixelWidth * preview.PixelHeight * 4L;
                }
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is InvalidDataException || ex is FormatException || ex is NotSupportedException ||
                    ex is System.Runtime.InteropServices.COMException || ex is ArgumentException)) throw;
                library.Warnings.Add(AppText.Get("SutNoPreview"));
            }
        }
    }
}
