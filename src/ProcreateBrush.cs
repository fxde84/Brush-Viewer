using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace BrushViewer
{
    internal sealed class ProcreateLibrary : BrushLibrary
    {
        public readonly List<ProcreateBrush> Presets = new List<ProcreateBrush>();
        internal string Path, Fingerprint;
        public string SetName { get; internal set; }
        internal long PreviewBytes;
    }

    internal sealed class ProcreateResource : PresetResource
    {
        internal string Role, Reference, Error;
        internal bool Second;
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
    }

    internal sealed class ProcreateBrush : PresetCard, INotifyPropertyChanged
    {
        internal ProcreateLibrary Library;
        internal string Prefix, ExportError;
        internal bool HasStoredName;
        public override string SourcePath { get { return Library.Path; } }
        internal override string Fingerprint { get { return Library.Fingerprint; } }
        internal override string Identity { get { return CatalogSource.PresetIdentity(this); } }
        public override bool CanJoinSet { get { return true; } }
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
