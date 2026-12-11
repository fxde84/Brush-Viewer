using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BrushViewer
{
    internal sealed class ProcreateLibrary : BrushLibrary
    {
        public readonly List<ProcreateBrush> Presets = new List<ProcreateBrush>();
        internal string Path, Fingerprint;
        public string SetName { get; internal set; }
        internal long PreviewBytes;
    }

    internal sealed class ProcreateResource
    {
        internal string Role, Reference, Error;
        internal bool Second;
        public BrushTip Tip { get; internal set; }
        public string Label
        {
            get { return (Second ? AppText.Get("ProcreateSecond") + " · " : "") + AppText.Get("Procreate" + Role); }
        }
        public string Detail
        {
            get
            {
                if (Tip != null) return Tip.Width + " × " + Tip.Height + " px";
                if (Reference != null) return AppText.Get("PcReference", Reference);
                return Error ?? AppText.Get("PcMissing");
            }
        }
        public bool Embedded { get { return Tip != null; } }
        public BitmapSource Thumbnail { get { return Tip == null ? null : BrushImages.Render(Tip, 80, Colors.Black); } }
    }

    internal sealed class ProcreateBrush : INotifyPropertyChanged
    {
        internal ProcreateLibrary Library;
        internal string Prefix, ExportError;
        internal bool HasStoredName;
        public string Name { get; internal set; }
        public string Source { get { return Path.GetFileName(Library.Path); } }
        public string SourcePath { get { return Library.Path; } }
        public BitmapSource Preview { get; internal set; }
        public List<ProcreateResource> Resources { get; private set; }
        public string Notes
        {
            get
            {
                var notes = Resources.Where(r => !r.Embedded).Select(r => r.Label + " · " + r.Detail).ToList();
                if (ExportError != null) notes.Insert(0, ExportError);
                return String.Join(Environment.NewLine, notes);
            }
        }

        private bool marked;
        public bool Marked
        {
            get { return marked; }
            set
            {
                if (marked == value) return;
                marked = value;
                var handler = PropertyChanged;
                if (handler != null) handler(this, new PropertyChangedEventArgs("Marked"));
            }
        }
        public event PropertyChangedEventHandler PropertyChanged;

        internal ProcreateBrush() { Resources = new List<ProcreateResource>(); }
    }
}
