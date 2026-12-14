using System.Collections.Generic;

namespace BrushViewer
{
    internal interface IPixelSource
    {
        byte[] Pixels();
    }

    public sealed class BrushTip
    {
        public string Name { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        // A mask uses Alpha. A color stamp stores four straight (unpremultiplied)
        // bytes per pixel in Bgra, including its original alpha channel.
        private byte[] alpha;
        internal IPixelSource MaskSource;
        internal IPixelSource ColorSource;
        private byte[] bgra;
        public byte[] Alpha
        {
            get { return MaskSource == null ? alpha : MaskSource.Pixels(); }
            set { MaskSource = null; alpha = value; }
        }
        internal long ResidentBytes { get { return MaskSource == null && ColorSource == null ? (bgra ?? alpha).LongLength : 0; } }
        internal long PixelBytes { get { return ColorSource != null ? 4L * Width * Height : MaskSource == null ? ResidentBytes : (long)Width * Height; } }

        internal BrushTip Snapshot()
        {
            if (ColorSource != null) return new BrushTip { Name = Name, Width = Width, Height = Height, Spacing = Spacing, Bgra = Bgra };
            return MaskSource == null ? this : new BrushTip { Name = Name, Width = Width, Height = Height,
                Spacing = Spacing, Alpha = Alpha };
        }
        public byte[] Bgra
        {
            get { return ColorSource == null ? bgra : ColorSource.Pixels(); }
            set { ColorSource = null; bgra = value; }
        }
        public int Spacing { get; set; }

        public BrushTip() { Spacing = 25; }
    }

    public class BrushLibrary
    {
        public List<BrushTip> Brushes { get; private set; }
        public List<string> Warnings { get; private set; }
        // Optional QuickLook image in the source archive, indexed by import note.
        internal readonly Dictionary<int, string> PreviewPaths = new Dictionary<int, string>();

        public BrushLibrary()
        {
            Brushes = new List<BrushTip>();
            Warnings = new List<string>();
        }
    }
}
