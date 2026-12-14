using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BrushViewer
{
    // A source owns its raster images. Several cards may refer to a single image.
    internal abstract class PresetLibrary : BrushLibrary
    {
        internal long PreviewBytes;
        internal abstract IEnumerable<PresetCard> Cards { get; }
    }

    internal sealed class BrushSetting
    {
        internal readonly string Key, Unit, SourceField;
        internal readonly double Value;
        internal bool Fallback { get { return SourceField == null; } }

        internal BrushSetting(string key, double value, string unit, string sourceField)
        {
            Key = key;
            Value = value;
            Unit = unit;
            SourceField = sourceField;
        }

        public string Label { get { return AppText.Get(Key); } }
        public string Display
        {
            get
            {
                string number = Unit == null ? AppText.Get(Value == 0 ? "SettingOff" : "SettingOn")
                    : Value.ToString("0.####") + Unit;
                return number + (Fallback ? " · " + AppText.Get("SettingFallback") : "");
            }
        }
        public string Origin { get { return SourceField ?? AppText.Get("SettingFallback"); } }
    }

    internal abstract class PresetCard<T> : PresetCard where T : PresetResource
    {
        public List<T> Resources { get; private set; }
        internal PresetCard() { Resources = new List<T>(); }
        internal override IEnumerable<PresetResource> Links { get { return Resources; } }
    }

    internal abstract class PresetCard
    {
        public List<BrushSetting> Settings { get; private set; }
        public bool HasSettings { get { return Settings.Count != 0; } }
        internal abstract IEnumerable<PresetResource> Links { get; }
        internal PresetCard() { Settings = new List<BrushSetting>(); }
        public string Name { get; internal set; }
        public virtual string Source { get { return System.IO.Path.GetFileName(SourcePath); } }
        public abstract string SourcePath { get; }
        private BitmapSource preview;
        internal System.Func<BitmapSource> LoadPreview;
        public BitmapSource Preview
        {
            get { return LoadPreview == null ? preview : LoadPreview(); }
            internal set { preview = value; }
        }
        internal abstract string Fingerprint { get; }
        internal abstract string Identity { get; }
        public abstract bool CanJoinSet { get; }
    }

    internal abstract class PresetResource
    {
        internal abstract string ResourceRole { get; }
        internal abstract string ReferenceId { get; }
        public BrushTip Tip { get; internal set; }
        public bool Embedded { get { return Tip != null; } }
        public BitmapSource Thumbnail { get { return Tip == null ? null : Tip.MaskSource == null && Tip.ColorSource == null ? BrushImages.Render(Tip, 80, Colors.Black) : AbrMask.Thumbnail(Tip, 80); } }
    }
}
