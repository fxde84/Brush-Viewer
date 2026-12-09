using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media.Imaging;

namespace BrushViewer
{
    public sealed class PackItem : INotifyPropertyChanged
    {
        private readonly BrushEntry entry;
        internal string Key { get; private set; }
        internal BrushTip Tip { get; private set; }
        internal long ByteCount { get { return (Tip.Bgra ?? Tip.Alpha).LongLength; } }
        public string Name { get { return Tip.Name; } }
        public string Size { get { return entry.Size; } }
        public string Source { get; private set; }
        public string SourcePath { get; private set; }
        public BitmapSource Thumbnail { get { return entry.Thumb; } }
        public event PropertyChangedEventHandler PropertyChanged;

        private PackItem(BrushEntry entry, string source, string sourcePath, string key)
        {
            this.entry = entry;
            Tip = entry.Tip;
            Source = source;
            SourcePath = sourcePath;
            Key = key;
        }

        internal PackItem(BrushEntry entry)
            : this(entry, Path.GetFileName(entry.SourcePath), entry.SourcePath, SourceKey(entry)) { }

        internal PackItem(BrushTip tip, string source, string key)
            : this(new BrushEntry(tip, 0), source, source, key) { }

        private static string SourceKey(BrushEntry entry)
        {
            string identity = entry.SourcePath.ToUpperInvariant() + "\0" + entry.Index.ToString(CultureInfo.InvariantCulture) + "\0" + entry.SourceVariant;
            using (var hash = SHA256.Create())
                return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(identity)));
        }

        internal void Rename(string name)
        {
            if (Tip.Name == name) return;
            Tip = new BrushTip
            {
                Name = name, Width = Tip.Width, Height = Tip.Height, Spacing = Tip.Spacing,
                Alpha = Tip.Alpha, Bgra = Tip.Bgra
            };
            var changed = PropertyChanged;
            if (changed != null) changed(this, new PropertyChangedEventArgs("Name"));
        }
    }

    internal sealed class BrushPack
    {
        internal const int MaxTips = 20000;
        internal const long MaxBytes = 512L * 1024 * 1024;
        private readonly HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
        private long bytes;
        private string name = "Mein Brush Pack", resolution = "";
        private int formatIndex;
        internal readonly ObservableCollection<PackItem> Items = new ObservableCollection<PackItem>();
        internal bool IsDirty { get; private set; }
        internal string ProjectPath { get; private set; }
        internal string Name
        {
            get { return name; }
            set { if (name != value) { name = value; IsDirty = true; } }
        }
        internal string Resolution
        {
            get { return resolution; }
            set { if (resolution != value) { resolution = value; IsDirty = true; } }
        }
        internal int FormatIndex
        {
            get { return formatIndex; }
            set { if (formatIndex != value) { formatIndex = value; IsDirty = true; } }
        }

        internal int Add(IEnumerable<BrushEntry> entries)
        {
            var pending = new HashSet<string>(StringComparer.Ordinal);
            var additions = entries.Select(entry => new PackItem(entry))
                .Where(item => !keys.Contains(item.Key) && pending.Add(item.Key)).ToArray();
            long addedBytes = additions.Sum(item => item.ByteCount);
            if (Items.Count + additions.Length > MaxTips || bytes + addedBytes > MaxBytes)
                throw new InvalidOperationException("Ein Pack kann bis zu 20.000 Spitzen und 512 MiB Bilddaten enthalten.");
            foreach (var item in additions)
            {
                keys.Add(item.Key);
                Items.Add(item);
            }
            bytes += addedBytes;
            IsDirty |= additions.Length > 0;
            return additions.Length;
        }

        internal void Remove(PackItem item)
        {
            if (!Items.Remove(item)) return;
            keys.Remove(item.Key);
            bytes -= item.ByteCount;
            IsDirty = true;
        }

        internal void Move(PackItem item, int delta)
        {
            int current = Items.IndexOf(item), target = current + delta;
            if (current < 0 || target < 0 || target >= Items.Count || delta == 0) return;
            Items.Move(current, target);
            IsDirty = true;
        }

        internal void Rename(PackItem item, string title)
        {
            if (item.Name == title || String.IsNullOrWhiteSpace(title)) return;
            item.Rename(title);
            IsDirty = true;
        }

        internal void Load(PackProject project, string path)
        {
            Items.Clear();
            keys.Clear();
            bytes = 0;
            name = project.Name;
            resolution = project.Resolution;
            formatIndex = project.FormatIndex;
            foreach (var item in project.Items)
            {
                keys.Add(item.Key);
                bytes += item.ByteCount;
                Items.Add(item);
            }
            MarkSaved(path);
        }

        internal void MarkSaved(string path)
        {
            ProjectPath = path;
            IsDirty = false;
        }
    }
}
