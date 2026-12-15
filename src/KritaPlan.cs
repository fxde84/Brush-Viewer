using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;

namespace BrushViewer
{
    internal enum Transfer { Kept, Approximate, Omitted, Unknown, Blocked }

    internal sealed class ConversionField
    {
        internal readonly Transfer Result;
        public string Property { get; private set; }
        public string Source { get; private set; }
        public string Target { get; private set; }
        public string Status { get { return AppText.Get("Convert" + Result); } }

        internal ConversionField(string property, string source, string target, Transfer result)
        {
            Property = property;
            Source = source;
            Target = target;
            Result = result;
        }
    }

    internal sealed class KritaMask
    {
        internal BrushTip Tip;
        internal string Mode;
        internal double Diameter, Angle, Ratio, Fade, Spacing, Scatter;
        internal bool BothAxes, Flip, X, Y;
    }

    // One plan per preset, even when several presets point at the same sample.
    internal sealed class KritaPlan
    {
        internal readonly AbrBrush Brush;
        internal readonly BrushTip Mask;
        internal readonly double Spacing, Diameter, Angle, Ratio, Fade;
        internal readonly bool Computed;
        internal readonly KritaMask Second;
        internal BrushTip SecondTip { get { return Second == null ? null : Second.Tip; } }
        internal readonly BrushTip Paper;
        internal readonly double PaperScale, PaperStrength;
        internal readonly bool PaperInvert;
        internal readonly int PaperMode;
        internal long EmbeddedBytes
        {
            get
            {
                long shared = Mask != null && Mask == SecondTip ? Mask.PixelBytes : 0;
                return MaskBytes - shared + (Paper == null ? 0 : Paper.PixelBytes);
            }
        }

        // Krita TexturingMode values. Unmatched modes use multiply.
        private static int TextureMode(string mode)
        {
            switch (mode)
            {
                case "Mltp": return 0;
                case "Sbtr": return 1;
                case "Drkn": return 4;
                case "CDdg": return 6;
                case "CBrn": return 7;
                case "hardMix": return 10;
                case "Hght": return 14;
                case "linearHeight": return 15;
                default: return -1;
            }
        }
        internal long MaskBytes { get { return (Mask == null ? 0 : Mask.PixelBytes) + (SecondTip == null ? 0 : SecondTip.PixelBytes); } }
        internal readonly bool SizePressure, OpacityPressure, BothAxes;
        internal readonly double Scatter, Rotation, SizeRandom, SizeFloor, OpacityFloor;

        private static double Percent(Dictionary<string, BrushSetting> settings, string key)
        {
            BrushSetting value;
            return settings.TryGetValue(key, out value) ? value.Value / 100 : 0;
        }

        internal readonly List<ConversionField> Fields = new List<ConversionField>();
        public string Name { get; private set; }
        public string File { get { return Brush.Source; } }
        public bool Available { get { return !Fields.Any(f => f.Result == Transfer.Blocked); } }
        public bool Limited { get { return Fields.Any(f => f.Result != Transfer.Kept); } }
        public string State { get { return AppText.Get(!Available ? "ConvertBlocked" : Limited ? "ConvertLimited" : "ConvertKept"); } }
        public bool Include { get; set; }
        public System.Windows.Media.Imaging.BitmapSource Image { get { return Brush.Preview; } }

        internal static KritaPlan[] Create(IEnumerable<AbrBrush> brushes)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var plans = new List<KritaPlan>();
            var suffix = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var brush in brushes)
            {
                string original = brush.Name.Replace('_', ' ').Trim();
                if (original.Length == 0) original = "FX";
                string name = original;
                int index;
                if (!suffix.TryGetValue(original, out index)) index = 1;
                while (!names.Add(name)) name = original + " (" + (++index) + ")";
                suffix[original] = index;
                plans.Add(new KritaPlan(brush, name));
            }
            return plans.ToArray();
        }

        internal readonly bool CanMask;

        internal KritaPlan WithMask(bool enabled)
        {
            return new KritaPlan(Brush, Name, enabled) { Include = Include };
        }

        private KritaPlan(AbrBrush brush, string name, bool useMask = true)
        {
            Brush = brush;
            Name = name;
            Mask = brush.Resources[0].Tip;
            bool valid = true;
            try { XmlConvert.VerifyXmlChars(name); }
            catch (XmlException) { valid = false; }
            Add("ConvertName", brush.GeneratedName ? "—" : brush.Name, name, !valid ? Transfer.Blocked :
                brush.GeneratedName ? Transfer.Unknown :
                name == brush.Name ? Transfer.Kept : Transfer.Approximate);
            var settings = brush.Settings.ToDictionary(s => s.Key);
            BrushSetting diameter, angle;
            bool hasDiameter = settings.TryGetValue("AbrDiameter", out diameter) && diameter.Value >= 1 && diameter.Value <= 10000;
            Angle = settings.TryGetValue("AbrAngle", out angle) ? angle.Value : 0;
            Computed = brush.Resources[0].Problem == "AbrComputed";
            if (Computed)
            {
                BrushSetting roundness, hardness;
                if (!hasDiameter || angle == null || !settings.TryGetValue("AbrRoundness", out roundness) ||
                    roundness.Value <= 0 || !settings.TryGetValue("AbrHardness", out hardness))
                {
                    Add("ConvertTip", brush.Resources[0].Detail, AppText.Get("ConvertInvalidShape"), Transfer.Blocked);
                    return;
                }
                Diameter = diameter.Value;
                Ratio = roundness.Value / 100;
                Fade = hardness.Value / 100;
                Add("ConvertTip", brush.Resources[0].Detail, AppText.Get("ConvertAuto"), Transfer.Approximate);
                Add("AbrRoundness", roundness.Display, roundness.Display, Transfer.Kept);
                Add("AbrHardness", hardness.Display, AppText.Get("ConvertFade", hardness.Display), Transfer.Approximate);
            }
            else
            {
                if (Mask == null)
                {
                    Add("ConvertTip", brush.Resources[0].Detail, AppText.Get("ConvertNeedTip"), Transfer.Blocked);
                    return;
                }
                int edge = Math.Max(Mask.Width, Mask.Height);
                string size = Mask.Width + " × " + Mask.Height + " px";
                if (edge > GimpBrushes.MaxGimpAxis || (Mask.MaskSource == null && Mask.Alpha == null) || Mask.Bgra != null)
                {
                    Add("ConvertTip", size, AppText.Get("ConvertLimit"), Transfer.Blocked);
                    return;
                }
                Diameter = hasDiameter ? diameter.Value : edge;
                Add("ConvertTip", size + " · " + brush.Depth + " bit", size + " · 8 bit",
                    brush.Depth > 8 ? Transfer.Approximate : Transfer.Kept);
            }
            if (brush.Unread)
                Add("ConvertSkipped", AppText.Get("ConvertUnsupported"), "—", Transfer.Unknown);
            var spacing = settings["CompareSpacing"];
            bool off = settings.ContainsKey("AbrSpacingActive") && settings["AbrSpacingActive"].Value == 0;
            bool fallback = spacing.Fallback || off || spacing.Value < 1;
            Spacing = fallback ? 25 : spacing.Value;
            Add("CompareSpacing", off ? AppText.Get("SettingOff") : spacing.Fallback ? "—" : spacing.Display,
                Spacing + " %" + (fallback ? " · " + AppText.Get("SettingFallback") : ""),
                off ? Transfer.Approximate : spacing.Fallback ? Transfer.Unknown :
                fallback ? Transfer.Approximate : Transfer.Kept);
            Add("AbrDiameter", diameter == null ? "—" : diameter.Display,
                Diameter + " px" + (hasDiameter ? "" : " · " + AppText.Get("SettingFallback")),
                hasDiameter ? Transfer.Kept : diameter == null ? Transfer.Unknown : Transfer.Approximate);
            Add("AbrAngle", angle == null ? "—" : angle.Display,
                angle == null ? "0° · " + AppText.Get("SettingFallback") : angle.Display,
                angle == null ? Transfer.Unknown : Angle == 0 ? Transfer.Kept : Transfer.Approximate);
            SizePressure = settings.ContainsKey("AbrSizePressure");
            OpacityPressure = settings.ContainsKey("AbrOpacityPressure");
            Scatter = Math.Min(5, Percent(settings, "AbrScatterJitter"));
            BothAxes = settings.ContainsKey("AbrAxes") && settings["AbrAxes"].Value != 0;
            Rotation = Percent(settings, "AbrAngleJitter");
            double minimum = Percent(settings, "AbrSizeMinimum");
            // Krita multiplies pressure and per-dab factors. Share the lower bound
            // between the two curves so their product never drops below the minimum.
            SizeRandom = Percent(settings, "AbrSizeJitter") * (1 - (SizePressure ? Math.Sqrt(minimum) : minimum));
            SizeFloor = SizePressure && minimum > 0 ? Math.Min(1, minimum / (1 - SizeRandom)) : 0;
            OpacityFloor = OpacityPressure ? Percent(settings, "AbrOpacityMinimum") : 0;
            var dual = brush.Resources.FirstOrDefault(r => r.ResourceRole == "dual/tip");
            if (dual != null)
            {
                if (useMask) Second = PlanMask(dual, settings);
                CanMask = !useMask || Second != null;
            }
            var texture = brush.Resources.FirstOrDefault(r => r.ResourceRole == "texture");
            if (texture != null && texture.Embedded)
            {
                Paper = texture.Tip;
                PaperScale = settings.ContainsKey("AbrTextureScale") ? Percent(settings, "AbrTextureScale") : 1;
                // Bound the scaled tile as well as the decoded source.
                if (Math.Ceiling(Paper.Width * PaperScale) * Math.Ceiling(Paper.Height * PaperScale) > AbrReader.MaxPatternPixels ||
                    Math.Max(Paper.Width, Paper.Height) * PaperScale > BrushScaling.MaxEdge)
                    PaperScale = 1;
                PaperStrength = settings.ContainsKey("AbrTextureDepth") ? Percent(settings, "AbrTextureDepth") : 1;
                PaperInvert = settings.ContainsKey("AbrTextureInvert") && settings["AbrTextureInvert"].Value != 0;
                int mode = TextureMode(brush.TextureBlend);
                PaperMode = Math.Max(0, mode);
                Add("ConvertTexture", texture.Detail, AppText.Get("ConvertPaper"), Transfer.Approximate);
                Add("AbrTextureMode", brush.TextureBlend ?? "—", AppText.Get("TextureMode" + PaperMode),
                    mode < 0 ? Transfer.Unknown : Transfer.Approximate);
                if (!settings.ContainsKey("AbrTextureScale")) Add("AbrTextureScale", "—", "100 %", Transfer.Unknown);
                if (!settings.ContainsKey("AbrTextureDepth")) Add("AbrTextureDepth", "—", "100 %", Transfer.Unknown);
            }
            foreach (var s in brush.Settings)
            {
                if (Computed && (s.Key == "AbrRoundness" || s.Key == "AbrHardness")) continue;
                if (s.Key.StartsWith("AbrSecond", StringComparison.Ordinal))
                {
                    if (Second == null || s.Key.EndsWith("Control", StringComparison.Ordinal))
                        Add(s.Key, s.Display, "—", Transfer.Omitted);
                    continue;
                }
                switch (s.Key)
                {
                    case "CompareSpacing": case "AbrSpacingActive": case "AbrAngle": case "AbrDiameter": break;
                    case "AbrSizeJitter": case "AbrAngleJitter": case "AbrScatterJitter":
                        double amount = s.Key == "AbrSizeJitter" ? SizeRandom : s.Key == "AbrAngleJitter" ? Rotation : Scatter;
                        Add(s.Key, s.Display, amount == 0 ? AppText.Get("SettingOff") :
                            (amount * 100).ToString("0.##") + " % · " + AppText.Get("ConvertRandom"),
                            s.Value == 0 ? Transfer.Kept : Transfer.Approximate);
                        break;
                    case "AbrSizeMinimum": case "AbrOpacityMinimum":
                        bool active = s.Key == "AbrSizeMinimum" ? SizePressure || Percent(settings, "AbrSizeJitter") > 0 : OpacityPressure;
                        Add(s.Key, s.Display, active ? s.Display : "—", active ? Transfer.Approximate : Transfer.Omitted);
                        break;
                    case "AbrAxes": case "AbrScatter":
                        if (Scatter > 0)
                            Add(s.Key, s.Display, AppText.Get(BothAxes ? "AbrAxes" : "ConvertAcross"), Transfer.Approximate);
                        else Add(s.Key, s.Display, AppText.Get("SettingOff"), s.Value == 0 ? Transfer.Kept : Transfer.Omitted);
                        break;
                    case "AbrDynamics": case "AbrTransfer":
                        bool shape = s.Key == "AbrDynamics";
                        bool pressure = shape ? SizePressure : OpacityPressure;
                        bool random = shape && (SizeRandom > 0 || Rotation > 0);
                        if (pressure || random)
                            Add(s.Key, s.Display, AppText.Get(random ? (pressure ? "ConvertCombined" : "ConvertRandom") : "ConvertLinear"), Transfer.Approximate);
                        else Add(s.Key, s.Display, AppText.Get("SettingOff"), s.Value == 0 ? Transfer.Kept : Transfer.Omitted);
                        break;
                    case "AbrTextureScale":
                        Add(s.Key, s.Display, Paper == null ? "—" : PaperScale == s.Value / 100 ? s.Display :
                            "100 % · " + AppText.Get("SettingFallback"), Paper == null ? Transfer.Omitted : Transfer.Approximate);
                        break;
                    case "AbrTextureDepth": case "AbrTextureInvert":
                        Add(s.Key, s.Display, Paper == null ? "—" : s.Display,
                            Paper == null ? Transfer.Omitted : Transfer.Approximate);
                        break;
                    case "AbrScatterCount":
                        Add(s.Key, s.Display, "1", s.Value == 1 ? Transfer.Kept : Transfer.Omitted);
                        break;
                    case "AbrSizePressure": case "AbrOpacityPressure":
                        Add(s.Key, s.Display, AppText.Get("ConvertLinear"), Transfer.Approximate);
                        break;
                    default:
                        if (s.Value == 0 && (s.Unit == null || s.Key.EndsWith("Jitter", StringComparison.Ordinal)))
                            Add(s.Key, s.Display, AppText.Get("SettingOff"), Transfer.Kept);
                        else Add(s.Key, s.Display, "—", Transfer.Omitted);
                        break;
                }
            }
            foreach (var r in brush.Resources.Skip(1).Where(r => r.ResourceRole == "texture" ? Paper == null : Second == null))
                Add(r.ResourceRole == "texture" ? "ConvertTexture" : "ConvertDual", r.Detail,
                    AppText.Get(Second == null ? "ConvertPrimaryOnly" : "ConvertNoPaper"), Transfer.Omitted);
        }

        private KritaMask PlanMask(AbrResource resource, Dictionary<string, BrushSetting> settings)
        {
            string mode;
            switch (Brush.DualBlend)
            {
                case "Mltp": mode = "multiply"; break;
                case "Drkn": mode = "darken"; break;
                case "Ovrl": mode = "overlay"; break;
                case "CBrn": mode = "burn"; break;
                case "linearBurn": mode = "linear_burn"; break;
                case "hardMix": mode = "hard_mix_photoshop"; break;
                // Linear height is a texture operation only. Approximate its
                // threshold with a clamped ramp instead of consuming the paper slot.
                case "linearHeight": mode = "hard_mix_softer_photoshop"; break;
                default:
                    Add("AbrSecondMode", Brush.DualBlend ?? "—", "—", Transfer.Unknown);
                    return null;
            }
            var tip = resource.Tip;
            bool computed = resource.Problem == "AbrComputed";
            BrushSetting size, angle, spacing;
            double ratio = Percent(settings, "AbrSecondRoundness");
            if (!settings.TryGetValue("AbrSecondSize", out size) || size.Value < 1 || size.Value > 10000 ||
                !settings.TryGetValue("AbrSecondAngle", out angle) ||
                !settings.TryGetValue("AbrSecondSpacing", out spacing) ||
                (computed ? ratio <= 0 || !settings.ContainsKey("AbrSecondHardness") :
                    tip == null || Math.Max(tip.Width, tip.Height) > GimpBrushes.MaxGimpAxis ||
                    (tip.MaskSource == null && tip.Alpha == null) || tip.Bgra != null))
                return null;

            Func<string, bool> on = key => settings.ContainsKey(key) && settings[key].Value != 0;
            double count = settings.ContainsKey("AbrSecondCount") ? settings["AbrSecondCount"].Value : 1;
            // Masking brushes stamp once per interval. Match the mean density
            // along the stroke, with a lower bound for very dense presets.
            count -= (count - 1) * Percent(settings, "AbrSecondJitter") / 2;
            bool off = settings.ContainsKey("AbrSecondInterval") && !on("AbrSecondInterval");
            var mask = new KritaMask {
                Tip = tip, Mode = mode, Diameter = size.Value, Angle = angle.Value,
                Ratio = ratio, Fade = Percent(settings, "AbrSecondHardness"),
                Spacing = Math.Max(1, (off || spacing.Value < 1 ? 25 : spacing.Value) / count),
                Scatter = Math.Min(5, Percent(settings, "AbrSecondScatter")),
                BothAxes = on("AbrSecondAxes"), Flip = on("AbrSecondFlip"),
                X = on("AbrSecondX"), Y = on("AbrSecondY")
            };
            Add("ConvertDual", resource.Detail, AppText.Get("ConvertMask"), Transfer.Approximate);
            string label = Brush.DualBlend == "Ovrl" ? "MaskOverlay" :
                Brush.DualBlend == "linearBurn" ? "MaskLinearBurn" : "TextureMode" + TextureMode(Brush.DualBlend);
            Add("AbrSecondMode", AppText.Get(label) + " (" + Brush.DualBlend + ")",
                AppText.Get(Brush.DualBlend == "linearHeight" ? "MaskRamp" : label), Transfer.Approximate);
            foreach (var s in settings.Values.Where(v => v.Key.StartsWith("AbrSecond", StringComparison.Ordinal)))
            {
                string target = s.Display;
                switch (s.Key)
                {
                    case "AbrSecondSize": target = (mask.Diameter / Diameter).ToString("0.####") + " ×"; break;
                    case "AbrSecondInterval": case "AbrSecondSpacing": target = mask.Spacing.ToString("0.####") + " %"; break;
                    case "AbrSecondScatter": target = (mask.Scatter * 100).ToString("0.##") + " %"; break;
                    case "AbrSecondJitter": case "AbrSecondCount": target = AppText.Get("ConvertDensity"); break;
                    case "AbrSecondHardness": target = AppText.Get("ConvertFade", s.Display); break;
                    case "AbrSecondCountControl": case "AbrSecondScatterControl": continue;
                    case "AbrSecondY":
                        if (mask.Flip && mask.Y) { Add(s.Key, s.Display, "—", Transfer.Omitted); continue; }
                        break;
                }
                Add(s.Key, s.Display, target, Transfer.Approximate);
            }
            return mask;
        }

        private void Add(string key, string from, string to, Transfer result)
        {
            Fields.Add(new ConversionField(AppText.Get(key), from, to, result));
        }
    }
}
