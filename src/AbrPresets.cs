using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BrushViewer
{
    internal sealed class AbrMeasure
    {
        internal readonly string Unit;
        internal readonly double Number;
        internal AbrMeasure(string unit, double number) { Unit = unit; Number = number; }
    }

    // Retain only the fields we can interpret, scoped to their containing object.
    internal sealed class AbrFields
    {
        internal bool Unread;
        internal readonly string Kind;
        private readonly Dictionary<string, object> values = new Dictionary<string, object>();
        internal AbrFields(string kind) { Kind = kind; }

        internal void Keep(string key, object value)
        {
            var nested = value as AbrFields;
            if ((nested != null && nested.Unread) || values.ContainsKey(key)) Unread = true;
            switch (key)
            {
                case "textureScale": case "textureDepth": case "InvT": case "textureBlendMode":
                case "Brsh": case "Nm  ": case "sampledData": case "Txtr": case "Idnt":
                case "BlnM": case "Flip": case "flipX": case "flipY": case "countDynamics":
                case "dualBrush": case "useDualBrush": case "useTexture": case "useTipDynamics":
                case "opVr": case "prVr": case "usePaintDynamics":
                case "useScatter": case "bothAxes": case "szVr": case "angleDynamics":
                case "minimumDiameter": case "Mnm ": case "Cnt ":
                case "scatterDynamics": case "jitter": case "bVTy": case "Intr":
                case "Spcn": case "Dmtr": case "Angl": case "Rndn": case "Hrdn":
                    values[key] = values.ContainsKey(key) ? null : value;
                    break;
                default:
                    Unread = true;
                    break;
            }
        }

        internal object Get(string key)
        {
            object value;
            return values.TryGetValue(key, out value) ? value : null;
        }
        internal string Text(string key)
        {
            string value = Get(key) as string;
            return String.IsNullOrWhiteSpace(value) ? null : value;
        }
        internal AbrFields Child(string key) { return Get(key) as AbrFields; }
        internal bool Active(string key) { return Object.Equals(Get(key), true); }
    }

    internal sealed class AbrLibrary : PresetLibrary
    {
        internal readonly Dictionary<BrushTip, int> SampleDepths = new Dictionary<BrushTip, int>();
        internal readonly Dictionary<string, BrushTip> Patterns = new Dictionary<string, BrushTip>(StringComparer.Ordinal);
        internal readonly HashSet<string> AmbiguousPatterns = new HashSet<string>(StringComparer.Ordinal);
        internal string Path, Hash, Version;
        public List<AbrBrush> Presets { get; private set; }
        internal AbrLibrary() { Presets = new List<AbrBrush>(); }
        internal override IEnumerable<PresetCard> Cards { get { return Presets; } }

        internal void Resolve(List<string> ids, Action<string> warn, long available)
        {
            if (Presets.Count == 0) return;
            var samples = new Dictionary<string, BrushTip>(StringComparer.Ordinal);
            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i];
                if (!String.IsNullOrWhiteSpace(id)) samples[id] = samples.ContainsKey(id) ? null : Brushes[i];
            }

            var previews = new Dictionary<BrushTip, BitmapSource>();
            var named = new HashSet<BrushTip>();
            foreach (var brush in Presets)
            {
                foreach (var link in brush.Resources)
                {
                    if (link.ResourceRole == "texture")
                    {
                        BrushTip paper;
                        if (link.ReferenceId == null || !Patterns.TryGetValue(link.ReferenceId, out paper))
                            link.Problem = "AbrPattern";
                        else if (paper == null)
                            link.Problem = AmbiguousPatterns.Contains(link.ReferenceId) ? "AbrAmbiguous" : "AbrInvalidPattern";
                        else { link.Tip = paper; link.Problem = null; }
                        continue;
                    }
                    if (link.Problem != null) continue;
                    BrushTip tip;
                    if (link.ReferenceId == null || !samples.TryGetValue(link.ReferenceId, out tip))
                        link.Problem = "AbrUnresolved";
                    else if (tip == null) link.Problem = "AbrAmbiguous";
                    else link.Tip = tip;
                    if (!link.Embedded) warn(brush.Name + " · " + link.Detail);
                }
                var primary = brush.Resources[0];
                if (primary.Embedded)
                {
                    brush.Depth = SampleDepths[primary.Tip];
                    if (named.Add(primary.Tip)) primary.Tip.Name = brush.Name;
                    if (primary.Tip.MaskSource != null)
                    {
                        brush.LoadPreview = () => AbrMask.Thumbnail(primary.Tip, 96);
                        continue;
                    }
                    BitmapSource preview;
                    if (!previews.TryGetValue(primary.Tip, out preview))
                    {
                        if (PreviewBytes + Math.Min(96, primary.Tip.Width) * Math.Min(96, primary.Tip.Height) * 4 > available)
                            throw new System.IO.InvalidDataException(AppText.Get("AbrPreviewMemory"));
                        preview = BrushImages.Render(primary.Tip, 96, Colors.Black);
                        previews.Add(primary.Tip, preview);
                        PreviewBytes += preview.PixelWidth * preview.PixelHeight * 4L;
                    }
                    brush.Preview = preview;
                }
                else if (primary.Problem == "AbrComputed")
                {
                    var key = new object();
                    brush.LoadPreview = () => AbrMask.Previews.Get(key, () => brush.Simulate(),
                        image => image == null ? 0 : image.PixelWidth * image.PixelHeight * 4L);
                }
            }
        }
    }

    internal sealed class AbrResource : PresetResource
    {
        private readonly string role, reference, title;
        internal string Problem;
        internal AbrResource(string role, AbrFields shape)
        {
            this.role = role;
            bool texture = role == "texture";
            if (shape != null)
            {
                reference = texture && shape.Kind != "Ptrn" ? null : shape.Text(texture ? "Idnt" : "sampledData");
                title = shape.Text("Nm  ");
                if (texture) Problem = "AbrPattern";
                else if (shape.Kind == "computedBrush") Problem = "AbrComputed";
                else if (shape.Kind != "sampledBrush") Problem = "AbrUnsupported";
            }
        }
        internal override string ResourceRole { get { return role; } }
        internal override string ReferenceId { get { return reference; } }
        public string Label
        {
            get
            {
                string label = AppText.Get(role == "texture" ? "SutTexture" : "SutTip", role == "dual/tip" ? 2 : 1);
                return title == null ? label : label + " · " + title;
            }
        }
        public string Detail
        {
            get
            {
                return Embedded ? Tip.Width + " × " + Tip.Height + " px"
                    : AppText.Get(Problem ?? "AbrUnresolved") + (reference == null ? "" : " · " + reference);
            }
        }
    }

    internal sealed class AbrBrush : PresetCard<AbrResource>
    {
        internal int Depth;
        internal readonly string TextureBlend, DualBlend;
        internal readonly bool Unread, GeneratedName;
        private readonly AbrLibrary library;
        private readonly string identity;
        public override string SourcePath { get { return library.Path; } }
        internal override string Fingerprint { get { return library.Hash; } }
        internal override string Identity { get { return identity; } }
        public override bool CanJoinSet { get { return false; } }
        public string Format { get { return "ABR"; } }
        public string Application { get { return AppText.Get("AbrVersionLabel", library.Version); } }
        public string Notes
        {
            get
            {
                var primary = Resources[0];
                return primary.Embedded ? AppText.Get("AbrMaskPreview")
                    : Preview != null ? AppText.Get("AbrSimulation") : AppText.Get(primary.Problem);
            }
        }

        internal AbrBrush(AbrLibrary library, AbrFields fields, string hash)
        {
            this.library = library;
            identity = "abr/" + hash;
            var shape = fields.Child("Brsh");
            Unread = fields.Unread;
            GeneratedName = fields.Text("Nm  ") == null && (shape == null || shape.Text("Nm  ") == null);
            Name = fields.Text("Nm  ") ?? (shape == null ? null : shape.Text("Nm  "))
                ?? AppText.Get("AbrFallbackName", library.Presets.Count + 1);
            Resources.Add(new AbrResource("tip", shape));
            var dual = fields.Child("dualBrush");
            if (dual != null && dual.Active("useDualBrush"))
                Resources.Add(new AbrResource("dual/tip", dual.Child("Brsh")));
            if (fields.Active("useTexture")) Resources.Add(new AbrResource("texture", fields.Child("Txtr")));

            if (!Measure(shape, "Spcn", "#Prc", "CompareSpacing", 0, 1000))
                Settings.Add(new BrushSetting("CompareSpacing", 25, " %", null));
            Flag(shape, "Intr", "AbrSpacingActive");
            Measure(shape, "Dmtr", "#Pxl", "AbrDiameter", 0, 100000);
            Measure(shape, "Angl", "#Ang", "AbrAngle", -360, 360);
            Measure(shape, "Rndn", "#Prc", "AbrRoundness", 0, 100);
            Measure(shape, "Hrdn", "#Prc", "AbrHardness", 0, 100);
            if (fields.Active("useTexture"))
            {
                TextureBlend = fields.Get("textureBlendMode") as string;
                if (!Measure(fields, "textureScale", "#Prc", "AbrTextureScale", 1, 1000)) Unread = true;
                if (!Measure(fields, "textureDepth", "#Prc", "AbrTextureDepth", 0, 100)) Unread = true;
                Flag(fields, "InvT", "AbrTextureInvert");
            }
            Flag(fields, "useScatter", "AbrScatter");
            if (fields.Active("useScatter"))
            {
                Flag(fields, "bothAxes", "AbrAxes");
                var scatter = fields.Child("scatterDynamics");
                Unread |= !ReadVariation(scatter, "AbrScatterJitter", "AbrScatterControl", 1000);
                if (fields.Get("Cnt ") is int)
                    Settings.Add(new BrushSetting("AbrScatterCount", (int)fields.Get("Cnt "), "", "Cnt "));
            }
            Flag(fields, "useTipDynamics", "AbrDynamics");
            if (fields.Active("useTipDynamics"))
            {
                var size = fields.Child("szVr");
                Unread |= !ReadVariation(size, "AbrSizeJitter", "AbrSizeControl", 100);
                Unread |= !ReadVariation(fields.Child("angleDynamics"), "AbrAngleJitter", "AbrAngleControl", 100);
                if (!Measure(fields, "minimumDiameter", "#Prc", "AbrSizeMinimum", 0, 100) &&
                    fields.Get("minimumDiameter") != null) Unread = true;
                if (size != null && size.Kind == "brVr" && Object.Equals(size.Get("bVTy"), 2))
                    Settings.Add(new BrushSetting("AbrSizePressure", 1, null, "szVr/bVTy"));
            }
            Flag(fields, "usePaintDynamics", "AbrTransfer");
            if (fields.Active("usePaintDynamics"))
            {
                var opacity = fields.Child("opVr");
                Unread |= !ReadVariation(opacity, "AbrOpacityJitter", "AbrOpacityControl", 100);
                if (opacity != null && opacity.Kind == "brVr" &&
                    !Measure(opacity, "Mnm ", "#Prc", "AbrOpacityMinimum", 0, 100) &&
                    opacity.Get("Mnm ") != null) Unread = true;
                Unread |= !ReadVariation(fields.Child("prVr"), "AbrFlowJitter", "AbrFlowControl", 100);
                if (opacity != null && opacity.Kind == "brVr" && Object.Equals(opacity.Get("bVTy"), 2))
                    Settings.Add(new BrushSetting("AbrOpacityPressure", 1, null, "opVr/bVTy"));
            }
            if (dual != null && dual.Active("useDualBrush"))
            {
                DualBlend = dual.Text("BlnM");
                var second = dual.Child("Brsh");
                Measure(second, "Spcn", "#Prc", "AbrSecondSpacing", 0, 1000);
                Measure(second, "Dmtr", "#Pxl", "AbrSecondSize", 0, 100000);
                Measure(second, "Angl", "#Ang", "AbrSecondAngle", -360, 360);
                Measure(second, "Rndn", "#Prc", "AbrSecondRoundness", 0, 100);
                Measure(second, "Hrdn", "#Prc", "AbrSecondHardness", 0, 100);
                Flag(second, "Intr", "AbrSecondInterval");
                Flag(second, "flipX", "AbrSecondX");
                Flag(second, "flipY", "AbrSecondY");
                Flag(dual, "Flip", "AbrSecondFlip");
                if (dual.Active("useScatter"))
                {
                    Flag(dual, "bothAxes", "AbrSecondAxes");
                    Unread |= !ReadVariation(dual.Child("scatterDynamics"), "AbrSecondScatter", "AbrSecondScatterControl", 1000);
                    Unread |= !ReadVariation(dual.Child("countDynamics"), "AbrSecondJitter", "AbrSecondCountControl", 100);
                    object count = dual.Get("Cnt ");
                    if (count is double || count is int)
                    {
                        double n = Convert.ToDouble(count);
                        if (n >= 1 && n <= 16 && n == Math.Truncate(n))
                            Settings.Add(new BrushSetting("AbrSecondCount", n, "", "dualBrush/Cnt "));
                        else Unread = true;
                    }
                }
            }
        }

        private bool ReadVariation(AbrFields variation, string label, string control, double maximum)
        {
            if (variation == null) return true;
            if (variation.Kind != "brVr") return false;
            bool valid = variation.Get("jitter") == null || Measure(variation, "jitter", "#Prc", label, 0, maximum);
            object mode = variation.Get("bVTy");
            if (mode is int && (int)mode != 0 && !((label == "AbrSizeJitter" || label == "AbrOpacityJitter") && (int)mode == 2))
                Settings.Add(new BrushSetting(control, (int)mode, "", "brVr/bVTy"));
            return valid && (mode == null || mode is int);
        }

        private bool Measure(AbrFields obj, string field, string unit, string label, double low, double high)
        {
            if (obj == null || (field == "jitter" && obj.Kind != "brVr")) return false;
            var value = obj.Get(field) as AbrMeasure;
            if (value == null || value.Unit != unit || !(value.Number >= low && value.Number <= high)) return false;
            Settings.Add(new BrushSetting(label, value.Number, unit == "#Prc" ? " %" : unit == "#Ang" ? "°" : " px",
                (label.StartsWith("AbrSecond", StringComparison.Ordinal) ? "dualBrush/" : "") +
                obj.Kind + "/" + field + " " + unit));
            return true;
        }

        private void Flag(AbrFields obj, string field, string label)
        {
            if (obj != null && obj.Get(field) is bool)
                Settings.Add(new BrushSetting(label, obj.Active(field) ? 1 : 0, null, obj.Kind + "/" + field));
        }

        // A bounded illustration only. This never becomes an exportable resource.
        internal BitmapSource Simulate(int side = 80)
        {
            var values = Settings.ToDictionary(x => x.Key, x => x.Value);
            double angle, roundness, hardness, diameter;
            if (!values.TryGetValue("AbrAngle", out angle) || !values.TryGetValue("AbrRoundness", out roundness) ||
                !values.TryGetValue("AbrHardness", out hardness) || !values.TryGetValue("AbrDiameter", out diameter) ||
                diameter <= 0 || roundness <= 0) return null;
            double radians = angle * Math.PI / 180, c = Math.Cos(radians), s = Math.Sin(radians);
            var pixels = new byte[side * side];
            double center = (side - 1) / 2.0, radius = side * 0.475;
            for (int i = 0; i < pixels.Length; i++)
            {
                double x = (i % side - center) / radius, y = (i / side - center) / radius;
                double u = c * x - s * y, v = (s * x + c * y) * 100 / roundness;
                double r = Math.Sqrt(u * u + v * v);
                if (r < 1) pixels[i] = (byte)(255 * Math.Min(1, (1 - r) / Math.Max(0.001, 1 - hardness / 100)));
            }
            return BrushImages.Render(new BrushTip { Width = side, Height = side, Alpha = pixels }, side, Colors.Black);
        }
    }
}
