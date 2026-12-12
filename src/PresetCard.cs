using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BrushViewer
{
    // Shared presentation only. Format-specific readers still own the preset data.
    internal abstract class PresetCard
    {
        public string Name { get; internal set; }
        public virtual string Source { get { return System.IO.Path.GetFileName(SourcePath); } }
        public abstract string SourcePath { get; }
        public BitmapSource Preview { get; internal set; }
        internal abstract string Fingerprint { get; }
        internal abstract string Identity { get; }
        public abstract bool CanJoinSet { get; }
    }

    internal abstract class PresetResource
    {
        public BrushTip Tip { get; internal set; }
        public bool Embedded { get { return Tip != null; } }
        public BitmapSource Thumbnail { get { return Tip == null ? null : BrushImages.Render(Tip, 80, Colors.Black); } }
    }
}
