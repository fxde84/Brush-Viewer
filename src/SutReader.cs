using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BrushViewer
{
    internal sealed class SutLibrary : PresetLibrary
    {
        public SutBrush Preset { get; internal set; }
        internal override IEnumerable<PresetCard> Cards { get { return new[] { Preset }; } }
    }

    internal sealed class SutBrush : PresetCard<SutResource>
    {
        internal string Path, Hash, Key, PreviewKind;
        public override string SourcePath { get { return Path; } }
        internal override string Fingerprint { get { return Hash; } }
        internal override string Identity { get { return Key; } }
        public override bool CanJoinSet { get { return false; } }
        public string Format { get { return "SUT"; } }
        public string Application { get { return "Clip Studio Paint"; } }
        public string Notes
        {
            get
            {
                string text = AppText.Get(PreviewKind ?? "SutNoPreview");
                if (!Resources.Any(r => r.Embedded && !r.Texture)) text += " · " + AppText.Get("SutNoTip");
                return text;
            }
        }

    }

    internal sealed class SutResource : PresetResource
    {
        internal bool Texture, Second, Inferred;
        internal string Path, Title, Problem;
        internal int Index;
        internal override string ResourceRole { get { return (Second ? "dual/" : "") + (Texture ? "texture" : "tip"); } }
        internal override string ReferenceId { get { return Path; } }
        public string Label
        {
            get
            {
                string role = AppText.Get(Texture ? "SutTexture" : "SutTip", Index);
                if (Second) role = AppText.Get("SutSecond") + " · " + role;
                return String.IsNullOrEmpty(Title) ? role : role + " · " + Title;
            }
        }
        public string Detail
        {
            get
            {
                if (Embedded) return Tip.Width + " × " + Tip.Height + " px" + (Inferred ? " · " + AppText.Get("SutInferred") : "");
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
                        ReadPart(db, preset, false);
                        if (db.Text("UseDualBrush") == "1") ReadPart(db, preset, true);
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

        private static void ReadPart(SutDatabase db, SutBrush preset, bool second)
        {
            string prefix = second ? "Dual" : "Brush";
            if (db.Text(prefix + "UsePatternImage") != "0")
                ReadReferences(preset, db.Blob(prefix + "PatternImageArray", 4 * MiB), false, second);
            string column = second ? "DualTextureImage" : "TextureImage";
            byte[] texture = db.Blob(column, MiB);
            if (texture != null) ReadReferences(preset, texture, true, second);
            else
            {
                string reference = db.Text(column);
                if (!String.IsNullOrWhiteSpace(reference))
                    preset.Resources.Add(new SutResource { Texture = true, Second = second, Path = reference, Index = 1 });
            }
        }

        // Array and record lengths are big-endian byte counts, strings are UTF-16LE.
        private static void ReadReferences(SutBrush brush, byte[] bytes, bool texture, bool second)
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
                    brush.Resources.Add(new SutResource { Path = path, Title = name, Index = i + 1, Texture = texture, Second = second });
                    pos = end;
                }
            }
            catch (InvalidDataException)
            {
                brush.Resources.Add(new SutResource { Problem = "SutInvalid", Texture = texture, Second = second, Index = brush.Resources.Count + 1 });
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
            var anonymous = new List<long>();
            db.Query("SELECT rowid AS FxRowId, * FROM MaterialFile LIMIT 2049");
            int rows = 0;
            while (db.Next())
            {
                if (++rows > 2048) throw SutDatabase.Invalid();
                string path = db.Text("OriginalPath");
                long id;
                if (!Int64.TryParse(db.Text("FxRowId"), out id) || id <= 0) id = 0;
                if (String.IsNullOrEmpty(path))
                {
                    if (String.IsNullOrEmpty(db.Text("CatalogPath")) && String.IsNullOrEmpty(db.Text("MaterialUuid")))
                        anonymous.Add(id);
                }
                else if (matches.Contains(path)) ids[path] = ids.ContainsKey(path) ? 0 : id;
            }
            if (rows > 0 && rows == anonymous.Count) MatchAnonymous(db, library.Preset, anonymous, ids);
            long budget = BrushPack.MaxBytes;
            foreach (var group in matches)
            {
                long id;
                if (!ids.TryGetValue(group.Key, out id)) continue;
                try
                {
                    byte[] layer = Unpack(MaterialData(db, id), group.Key, library);
                    var original = SutLayer.Read(layer, "", budget - library.PreviewBytes);
                    foreach (var resource in group)
                    {
                        budget -= (original.Bgra ?? original.Alpha).LongLength;
                        if (budget < library.PreviewBytes) throw new IOException(AppText.Get("LibraryCapacity"));
                        resource.Tip = new BrushTip { Name = library.Preset.Name + " · " + resource.Label,
                            Width = original.Width, Height = original.Height, Alpha = original.Alpha, Bgra = original.Bgra };
                    }
                }
                catch (InvalidDataException)
                {
                    foreach (var resource in group) resource.Problem = "SutLayer";
                }
            }
        }

        private static byte[] MaterialData(SutDatabase db, long id)
        {
            if (id <= 0) throw SutDatabase.Invalid();
            db.Query("SELECT FileData FROM MaterialFile WHERE rowid=" + id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (!db.Next()) throw SutDatabase.Invalid();
            byte[] data = db.Blob("FileData", 128 * MiB);
            if (data == null) throw SutDatabase.Invalid();
            return data;
        }

        // Some SUTs omit every material identifier. Only accept a complete bijection
        // between active installed references and archive (role, layer name) pairs.
        private static void MatchAnonymous(SutDatabase db, SutBrush preset, List<long> rows, Dictionary<string, long> ids)
        {
            var pending = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var resource in preset.Resources)
            {
                if (String.IsNullOrEmpty(resource.Path)) return;
                string[] parts = resource.Path.Split(':');
                if (parts.Length != 6 || parts[0] != "." || parts[1] != "Install" ||
                    parts[2].Length == 0 || parts[3].Length == 0 || parts[4] != "data" ||
                    (parts[5] != "material.layer" && parts[5] != "material_0.layer")) return;
                string key = (resource.Texture ? "PaperTexture" : "BrushPattern") + "/data/" + parts[5];
                if (pending.ContainsKey(key)) return;
                pending.Add(key, resource.Path);
            }
            if (pending.Count != rows.Count) return;
            var resolved = new Dictionary<string, long>(StringComparer.Ordinal);
            try
            {
                foreach (long id in rows)
                {
                    var entries = Entries(MaterialData(db, id));
                    var layers = entries.Keys.Where(n => n.EndsWith(".layer", StringComparison.Ordinal)).ToArray();
                    ArraySegment<byte> xml;
                    if (layers.Length != 1 || !entries.TryGetValue("icedata/layerData.xml", out xml) || xml.Count > 256 * 1024) return;
                    var doc = new XmlDocument { XmlResolver = null };
                    using (var stream = new MemoryStream(xml.Array, xml.Offset, xml.Count))
                    using (var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                        doc.Load(reader);
                    var roles = doc.SelectNodes("/infolist/info/datalist[@key='systemtag']/data[.='BrushPattern' or .='PaperTexture']");
                    if (roles.Count != 1) return;
                    string key = roles[0].InnerText + "/" + layers[0];
                    string path;
                    if (!pending.TryGetValue(key, out path)) return;
                    pending.Remove(key);
                    resolved.Add(path, id);
                }
            }
            catch (XmlException) { return; }
            catch (InvalidDataException) { return; }
            foreach (var pair in resolved) ids.Add(pair.Key, pair.Value);
            foreach (var resource in preset.Resources) resource.Inferred = true;
        }

        // Read regular files in memory only. Neither external references nor tar paths
        // are used as file system paths, even when a material is missing.
        private static byte[] Unpack(byte[] tar, string reference, SutLibrary library)
        {
            int split = reference.LastIndexOf(":data:", StringComparison.Ordinal);
            string expected = split < 0 ? null : "data/" + reference.Substring(split + 6);
            var entries = Entries(tar);
            ArraySegment<byte> entry;
            if (library.Preset.Preview == null && entries.TryGetValue("thumbnail/thumbnail.png", out entry) && entry.Count <= 16 * MiB)
                Preview(library, entry.ToArray(), "SutThumbnail");
            if (expected == null || !entries.TryGetValue(expected, out entry)) throw SutDatabase.Invalid();
            return entry.ToArray();
        }

        private static Dictionary<string, ArraySegment<byte>> Entries(byte[] tar)
        {
            var entries = new Dictionary<string, ArraySegment<byte>>(StringComparer.Ordinal);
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
                    if (entries.Count >= 1024 || entries.ContainsKey(name)) throw SutDatabase.Invalid();
                    entries.Add(name, new ArraySegment<byte>(tar, pos + 512, size));
                }
                pos += 512 + ((size + 511) / 512) * 512;
            }
            return entries;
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
