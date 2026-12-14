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
        private BrushEntry entry;
        internal string Key { get; private set; }
        internal BrushTip Tip { get; private set; }
        internal long ByteCount { get { return Tip.PixelBytes; } }
        internal LinkedListNode<PackItem> PixelNode { get; set; }
        internal string PixelKey { get; set; }
        internal PackItem PixelPeer
        {
            get
            {
                if (PixelNode == null || PixelNode.List.Count < 2) return null;
                return (PixelNode.Next ?? PixelNode.List.First).Value;
            }
        }

        public string PixelMatchHint
        {
            get { return PixelPeer == null ? "" : AppText.Get("PixelMatchHint", PixelPeer.Name); }
        }

        internal void NotifyPixelPeer()
        {
            var changed = PropertyChanged;
            if (changed != null) changed(this, new PropertyChangedEventArgs("PixelMatchHint"));
        }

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

        internal void Detach()
        {
            if (Tip.MaskSource == null) return;
            Tip = Tip.Snapshot();
            entry = new BrushEntry(Tip, entry.Index);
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
        private readonly Dictionary<string, LinkedList<PackItem>> pixelGroups = new Dictionary<string, LinkedList<PackItem>>();
        private long bytes;
        private string name, resolution = "";
        private int formatIndex;
        internal readonly ObservableCollection<PackItem> Items = new ObservableCollection<PackItem>();
        internal bool IsDirty { get; private set; }
        internal string ProjectPath { get; private set; }
        internal string Name
        {
            get { return name ?? AppText.Get("DefaultPackName"); }
            set { if (Name != value) { name = value; IsDirty = true; } }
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

        private static string PixelKey(BrushTip tip)
        {
            // A mask exports as black BGRA with the mask values in the alpha channel.
            // Hash the same pixels in chunks to avoid allocating a full expanded image.
            using (var hash = SHA256.Create())
            {
                if (tip.Bgra != null) hash.ComputeHash(tip.Bgra);
                else
                {
                    byte[] alpha = tip.Alpha;
                    byte[] block = new byte[Math.Min(alpha.Length, 4096) * 4];
                    for (int start = 0; start < alpha.Length; )
                    {
                        int count = Math.Min(block.Length / 4, alpha.Length - start);
                        for (int i = 0; i < count; i++) block[4 * i + 3] = alpha[start + i];
                        hash.TransformBlock(block, 0, count * 4, null, 0);
                        start += count;
                    }
                    hash.TransformFinalBlock(new byte[0], 0, 0);
                }
                return tip.Width + "x" + tip.Height + "/" + Convert.ToBase64String(hash.Hash);
            }
        }

        private void AddItem(PackItem item)
        {
            if (item.PixelKey == null) item.PixelKey = PixelKey(item.Tip);
            LinkedList<PackItem> group;
            if (!pixelGroups.TryGetValue(item.PixelKey, out group))
            {
                group = new LinkedList<PackItem>();
                pixelGroups.Add(item.PixelKey, group);
            }
            var previous = group.Last;
            item.PixelNode = group.AddLast(item);
            if (previous != null) previous.Value.NotifyPixelPeer();
            keys.Add(item.Key);
            bytes += item.ByteCount;
            Items.Add(item);
        }

        internal int Add(IEnumerable<BrushEntry> entries)
        {
            var items = Prepare(entries);
            Resolve(items, System.Threading.CancellationToken.None);
            return Append(items);
        }

        internal PackItem[] Prepare(IEnumerable<BrushEntry> entries)
        {
            var pending = new HashSet<string>(StringComparer.Ordinal);
            var additions = entries.Select(entry => new PackItem(entry))
                .Where(item => !keys.Contains(item.Key) && pending.Add(item.Key)).ToArray();
            long addedBytes = additions.Sum(item => item.ByteCount);
            if (Items.Count + additions.Length > MaxTips || bytes + addedBytes > MaxBytes)
                throw new InvalidOperationException(AppText.Get("PackCapacity"));
            return additions;
        }

        // Resolve every source before mutating the pack.
        internal static void Resolve(PackItem[] additions, System.Threading.CancellationToken token)
        {
            foreach (var item in additions)
            {
                token.ThrowIfCancellationRequested();
                item.Detach();
                item.PixelKey = PixelKey(item.Tip);
            }
        }

        internal int Append(PackItem[] additions)
        {
            foreach (var item in additions) AddItem(item);
            IsDirty |= additions.Length > 0;
            return additions.Length;
        }

        internal void Remove(PackItem item)
        {
            if (!Items.Remove(item)) return;
            var node = item.PixelNode;
            var group = node.List;
            var previous = node.Previous ?? group.Last;
            group.Remove(node);
            item.PixelNode = null;
            if (group.Count == 0) pixelGroups.Remove(item.PixelKey);
            else previous.Value.NotifyPixelPeer();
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
            if (item.PixelPeer != null)
                (item.PixelNode.Previous ?? item.PixelNode.List.Last).Value.NotifyPixelPeer();
            IsDirty = true;
        }

        internal void Load(PackProject project, string path)
        {
            Items.Clear();
            keys.Clear();
            pixelGroups.Clear();
            bytes = 0;
            name = project.Name;
            resolution = project.Resolution;
            formatIndex = project.FormatIndex;
            foreach (var item in project.Items) AddItem(item);
            MarkSaved(path);
        }

        internal void MarkSaved(string path)
        {
            ProjectPath = path;
            IsDirty = false;
        }
    }
}
