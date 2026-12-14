using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows.Media;
using System.Xml;

namespace BrushViewer
{
    internal sealed class KritaLibrary : PresetLibrary
    {
        public List<KritaBrush> Presets { get; private set; }
        internal string Hash;
        internal override IEnumerable<PresetCard> Cards { get { return Presets; } }
        internal KritaLibrary() { Presets = new List<KritaBrush>(); }
    }

    internal sealed class KritaBrush : PresetCard<KritaResource>
    {
        internal string File, Hash, Member, Engine, Problem;
        public override string SourcePath { get { return File; } }
        public override string Source { get { return Member == null ? base.Source : base.Source + " · " + Member; } }
        internal override string Fingerprint { get { return Hash; } }
        internal override string Identity { get { return "kpp/" + (Member ?? Hash); } }
        public override bool CanJoinSet { get { return false; } }
        public string Format { get { return "KPP"; } }
        public string Application { get { return "Krita"; } }
        public string Notes
        {
            get
            {
                var parts = new List<string>();
                if (!String.IsNullOrEmpty(Engine)) parts.Add(Engine);
                if (Preview != null) parts.Add(AppText.Get("KritaPreview"));
                if (Problem != null) parts.Add(AppText.Get(Problem));
                if (!Resources.Any(r => !r.Texture)) parts.Add(AppText.Get("KritaNoTip"));
                return String.Join(" · ", parts);
            }
        }
    }

    internal sealed class KritaResource : PresetResource
    {
        internal bool Texture, Mask, Generated;
        internal string File, Problem;
        internal int Index;
        internal override string ResourceRole { get { return (Mask ? "mask/" : "") + (Texture ? "texture" : "tip"); } }
        internal override string ReferenceId { get { return File; } }
        public string Label
        {
            get
            {
                string role = Generated ? AppText.Get("KritaAuto") : AppText.Get(Texture ? "SutTexture" : "SutTip", Index);
                if (Mask) role = AppText.Get("KritaMask") + " · " + role;
                return String.IsNullOrEmpty(File) ? role : role + " · " + File;
            }
        }
        public string Detail
        {
            get
            {
                if (!Embedded) return AppText.Get(Problem ?? "KritaNoTip");
                return Tip.Width + " × " + Tip.Height + " px" + (Problem == null ? "" : " · " + AppText.Get(Problem));
            }
        }
    }

    internal sealed class KritaReader
    {
        private const int MiB = 1024 * 1024;
        private const int MaxPreset = 32 * MiB;
        private const string Pattern = "Texture/Pattern/";
        private readonly KritaLibrary library = new KritaLibrary();
        private KritaBundle bundle;
        // A shared pattern has one gallery image, but each preset keeps its own link.
        private readonly Dictionary<string, BrushTip> papers = new Dictionary<string, BrushTip>(StringComparer.Ordinal);
        private long remaining = BrushPack.MaxBytes;

        internal static BrushLibrary Read(string path)
        {
            return new KritaReader().Load(Path.GetFullPath(path));
        }

        private static System.Windows.Media.Imaging.BitmapSource Thumbnail(byte[] data)
        {
            using (var png = new MemoryStream(data))
                return BrushImages.Render(BrushPng.ReadTip(png, "", 32 * MiB), 280, Colors.Black);
        }

        // Catalog selection needs one thumbnail, even for bundles containing hundreds of tips.
        internal static System.Windows.Media.Imaging.BitmapSource BundlePreview(Stream input, int index)
        {
            input.Position = 0;
            using (var zip = new ZipArchive(input, ZipArchiveMode.Read, true))
            {
                var bundle = new KritaBundle(input, zip);
                byte[] data = bundle.Read(bundle.Presets[index], MaxPreset);
                KritaPreset.Read(data);
                return Thumbnail(data);
            }
        }

        private KritaLibrary Load(string path)
        {
            using (var file = File.OpenRead(path))
            {
                if (file.Length == 0 || file.Length > BrushPack.MaxBytes) throw KritaPreset.Invalid();
                library.Hash = BrushFiles.Fingerprint(file);
                file.Position = 0;
                if (String.Equals(Path.GetExtension(path), ".kpp", StringComparison.OrdinalIgnoreCase))
                {
                    if (file.Length > MaxPreset) throw KritaPreset.Invalid();
                    using (var input = new BinaryReader(file))
                        AddPreset(path, null, input.ReadBytes((int)file.Length));
                }
                else
                {
                    using (var zip = new ZipArchive(file, ZipArchiveMode.Read))
                    {
                        bundle = new KritaBundle(file, zip);
                        foreach (string member in bundle.Presets)
                        {
                            CheckCapacity();
                            try { AddPreset(path, member, bundle.Read(member, MaxPreset)); }
                            catch (Exception ex)
                            {
                                if (!DataError(ex)) throw;
                                var missing = Card(path, member);
                                missing.Problem = "KritaMissing";
                                library.Presets.Add(missing);
                                library.Warnings.Add(member + " · " + AppText.Get(missing.Problem));
                            }
                        }
                    }
                }
            }
            return library;
        }

        private void CheckCapacity()
        {
            if (library.Brushes.Count + library.Presets.Count >= BrushPack.MaxTips || remaining <= 0)
                throw new IOException(AppText.Get("LibraryCapacity"));
        }

        private static bool DataError(Exception ex)
        {
            return ex is InvalidDataException || ex is EndOfStreamException || ex is XmlException ||
                ex is FormatException || ex is ArgumentException || ex is NotSupportedException ||
                ex is System.Runtime.InteropServices.COMException;
        }

        private KritaBrush Card(string path, string member)
        {
            return new KritaBrush { File = path, Hash = library.Hash, Member = member,
                Name = Path.GetFileNameWithoutExtension(member ?? path) };
        }

        private void AddPreset(string path, string member, byte[] data)
        {
            var preset = KritaPreset.Read(data);
            var brush = Card(path, member);
            string name = preset.GetAttribute("name");
            if (!String.IsNullOrWhiteSpace(name)) brush.Name = name;
            brush.Engine = preset.GetAttribute("paintopid");
            if (member != null && !bundle.Listed(member))
            {
                brush.Problem = "KritaUnlisted";
                library.Warnings.Add(member + " · " + AppText.Get(brush.Problem));
            }
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (XmlElement parameter in preset.SelectNodes("param"))
            {
                string key = parameter.GetAttribute("name");
                if (fields.ContainsKey(key)) throw KritaPreset.Invalid();
                fields.Add(key, parameter.InnerText);
            }
            try
            {
                brush.Preview = Thumbnail(data);
                long bytes = brush.Preview.PixelWidth * brush.Preview.PixelHeight * 4L;
                remaining -= bytes;
                library.PreviewBytes += bytes;
            }
            catch (Exception ex)
            {
                if (!DataError(ex)) throw;
                library.Warnings.Add(brush.Name + " · " + AppText.Get("SutNoPreview"));
            }
            CheckCapacity();
            library.Presets.Add(brush);
            ReadPart(brush, preset, fields, false);
            if (Enabled(fields, "MaskingBrush/Enabled")) ReadPart(brush, preset, fields, true);
            foreach (var r in brush.Resources)
                if (r.Problem != null) library.Warnings.Add(brush.Name + " · " + r.Label + " · " + r.Detail);
        }

        private static string Field(Dictionary<string, string> fields, string key)
        {
            string value;
            return fields.TryGetValue(key, out value) ? value : "";
        }

        private static bool Enabled(Dictionary<string, string> fields, string key)
        {
            string value = Field(fields, key);
            return value == "1" || String.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
        }

        private void ReadPart(KritaBrush brush, XmlElement preset, Dictionary<string, string> fields, bool mask)
        {
            string prefix = mask ? "MaskingBrush/Preset/" : "";
            string description = Field(fields, prefix + "brush_definition");
            if (description.Length > 0)
            {
                var tip = new KritaResource { Mask = mask, Index = 1 };
                try
                {
                    var definition = KritaPreset.Xml(description);
                    if (definition.Name != "Brush") throw KritaPreset.Invalid();
                    tip.Generated = definition.GetAttribute("type") == "auto_brush";
                    if (!tip.Generated)
                        Resolve(brush, preset, tip, definition.GetAttribute("filename"), definition.GetAttribute("md5sum"), "");
                }
                catch (Exception ex)
                {
                    if (!DataError(ex)) throw;
                    tip.Problem = "KritaUnreadable";
                }
                if (!tip.Embedded) brush.Resources.Add(tip);
            }
            prefix += Pattern;
            if (!Enabled(fields, prefix + "Enabled")) return;
            var texture = new KritaResource { Texture = true, Mask = mask, Index = 1 };
            try
            {
                Resolve(brush, preset, texture, Field(fields, prefix + "PatternFileName"),
                    Field(fields, prefix + "PatternMD5Sum"), Field(fields, prefix + "Pattern"));
            }
            catch (Exception ex)
            {
                if (!DataError(ex)) throw;
                texture.Problem = "KritaUnreadable";
            }
            if (!texture.Embedded) brush.Resources.Add(texture);
        }

        private static string Leaf(string value)
        {
            return value.Substring(value.LastIndexOfAny(new[] { '/', '\\', ':' }) + 1);
        }

        private void Resolve(KritaBrush brush, XmlElement preset, KritaResource reference, string file, string hash, string inline)
        {
            string paperKey = null;
            string folder = reference.Texture ? "patterns" : "brushes";
            string name = reference.File = Leaf(file);
            byte[] data;
            if (inline.Length > 0)
            {
                // Older bytearray parameters wrap the base64 PNG a second time.
                data = Convert.FromBase64String(inline);
                if (data.Length > 0 && data[0] == 'i')
                    data = Convert.FromBase64String(System.Text.Encoding.ASCII.GetString(data));
                name = "pattern.png";
            }
            else
            {
                var candidates = preset.SelectNodes("resources/resource").OfType<XmlElement>()
                    .Where(e => e.GetAttribute("type") == folder &&
                        (hash.Length > 0 ? String.Equals(e.GetAttribute("md5sum"), hash, StringComparison.OrdinalIgnoreCase) :
                        KritaBundle.Safe(file) && (file.Contains("/") ? e.GetAttribute("filename") == file :
                            Leaf(e.GetAttribute("filename")) == name))).Take(2).ToArray();
                if (candidates.Length > 1) { reference.Problem = "KritaAmbiguous"; return; }
                if (candidates.Length == 1)
                {
                    var embedded = candidates[0];
                    name = reference.File = Leaf(embedded.GetAttribute("filename"));
                    data = Convert.FromBase64String(embedded.InnerText);
                    KritaBundle.Verify(data, embedded.GetAttribute("md5sum"));
                }
                else
                {
                    string problem = "KritaLink";
                    string key = bundle == null ? null : bundle.Find(folder, file, hash, out problem);
                    if (key == null) { reference.Problem = problem; return; }
                    name = reference.File = Leaf(key);
                    if (reference.Texture && key.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && hash.Length == 32)
                    {
                        paperKey = hash + "/" + key;
                        BrushTip shared;
                        if (papers.TryGetValue(paperKey, out shared))
                        {
                            reference.Tip = shared;
                            brush.Resources.Add(reference);
                            return;
                        }
                    }
                    data = bundle.Read(key, 128 * MiB);
                }
                KritaBundle.Verify(data, hash);
            }
            if (name.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)) { reference.Problem = "KritaVector"; return; }
            var frames = Decode(data, name, reference);
            for (int i = 0; i < frames.Count; i++)
            {
                var frame = frames[i];
                CheckCapacity();
                var item = reference;
                if (reference.Embedded)
                    item = new KritaResource { Mask = reference.Mask, Texture = reference.Texture, File = reference.File, Index = i + 1 };
                frame.Name = brush.Name + " · " + item.Label;
                item.Tip = frame;
                if (paperKey != null) papers[paperKey] = frame;
                brush.Resources.Add(item);
                library.Brushes.Add(frame);
                remaining -= (frame.Bgra ?? frame.Alpha).LongLength;
            }
        }

        private List<BrushTip> Decode(byte[] data, string name, KritaResource reference)
        {
            var tips = new List<BrushTip>();
            using (var input = new MemoryStream(data))
            {
                long budget = remaining;
                switch (Path.GetExtension(name).ToLowerInvariant())
                {
                    case ".png":
                        KritaPreset.CheckPng(data, false);
                        tips.Add(BrushPng.ReadTip(input, name, budget, true));
                        break;
                    case ".gbr":
                        if (reference.Texture) throw KritaPreset.Invalid();
                        tips.Add(GimpBrushes.ReadTip(input, name, ref budget));
                        if (input.Position != input.Length) throw KritaPreset.Invalid();
                        break;
                    case ".gih":
                        if (reference.Texture) throw KritaPreset.Invalid();
                        var pipe = GimpBrushes.ReadPipe(input, name, budget);
                        if (pipe.Warnings.Count != 0) reference.Problem = "KritaPipe";
                        return pipe.Brushes;
                    case ".pat":
                        if (!reference.Texture) throw KritaPreset.Invalid();
                        tips.Add(ReadPattern(data, budget));
                        break;
                    default: throw KritaPreset.Invalid();
                }
            }
            return tips;
        }

        private static BrushTip ReadPattern(byte[] data, long budget)
        {
            int header = KritaPreset.Number(data, 0), width = KritaPreset.Number(data, 8);
            int height = KritaPreset.Number(data, 12), channels = KritaPreset.Number(data, 16);
            long count = (long)width * height;
            if (header < 24 || KritaPreset.Number(data, 4) != 1 || KritaPreset.Number(data, 20) != 0x47504154 ||
                width <= 0 || height <= 0 || width > BrushScaling.MaxEdge || height > BrushScaling.MaxEdge ||
                count > BrushScaling.MaxPixels || count * 4 > budget || channels < 1 || channels > 4 ||
                header + count * channels != data.Length) throw KritaPreset.Invalid();
            var bgra = new byte[count * 4];
            for (int i = 0, pos = header; i < bgra.Length; i += 4, pos += channels)
            {
                bgra[i] = data[pos + (channels >= 3 ? 2 : 0)];
                bgra[i + 1] = data[pos + (channels >= 3 ? 1 : 0)];
                bgra[i + 2] = data[pos];
                bgra[i + 3] = channels % 2 == 0 ? data[pos + channels - 1] : (byte)255;
            }
            return new BrushTip { Width = width, Height = height, Bgra = bgra };
        }
    }
}
