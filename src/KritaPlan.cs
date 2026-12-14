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

    // One plan per preset, even when several presets point at the same sample.
    internal sealed class KritaPlan
    {
        internal readonly AbrBrush Brush;
        internal readonly BrushTip Mask;
        internal readonly double Spacing, Diameter, Angle, Ratio, Fade;
        internal readonly bool Computed;
        internal long MaskBytes { get { return Mask == null ? 0 : Mask.PixelBytes; } }
        internal readonly bool SizePressure, OpacityPressure;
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

        private KritaPlan(AbrBrush brush, string name)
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
            foreach (var s in brush.Settings)
            {
                if (Computed && (s.Key == "AbrRoundness" || s.Key == "AbrHardness")) continue;
                switch (s.Key)
                {
                    case "CompareSpacing": case "AbrSpacingActive": case "AbrAngle": case "AbrDiameter": break;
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
            foreach (var r in brush.Resources.Skip(1))
                Add(r.ResourceRole == "texture" ? "ConvertTexture" : "ConvertDual", r.Detail,
                    AppText.Get("ConvertPrimaryOnly"), Transfer.Omitted);
        }

        private void Add(string key, string from, string to, Transfer result)
        {
            Fields.Add(new ConversionField(AppText.Get(key), from, to, result));
        }
    }
}
