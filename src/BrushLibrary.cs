using System.Collections.Generic;

namespace BrushViewer
{
    public sealed class BrushTip
    {
        public string Name { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        // A mask uses Alpha. A color stamp stores four straight (unpremultiplied)
        // bytes per pixel in Bgra, including its original alpha channel.
        public byte[] Alpha { get; set; }
        public byte[] Bgra { get; set; }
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
