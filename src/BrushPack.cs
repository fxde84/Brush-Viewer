using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;

namespace BrushViewer
{
    public sealed class PackItem
    {
        private readonly BrushEntry entry;
        private readonly string source;
        internal string Key { get; private set; }
        internal BrushTip Tip { get { return entry.Tip; } }
        internal long ByteCount { get { return (Tip.Bgra ?? Tip.Alpha).LongLength; } }
        public string Name { get { return entry.Name; } }
        public string Size { get { return entry.Size; } }
        public string Source { get { return Path.GetFileName(source); } }
        public string SourcePath { get { return source; } }
        public BitmapSource Thumbnail { get { return entry.Thumb; } }

        internal PackItem(string source, BrushEntry entry)
        {
            this.source = source;
            this.entry = entry;
            Key = source + "\0" + entry.Index.ToString(CultureInfo.InvariantCulture);
        }
    }

    internal sealed class BrushPack
    {
        internal const int MaxTips = 20000;
        internal const long MaxBytes = 512L * 1024 * 1024;
        private readonly HashSet<string> keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private long bytes;
        internal readonly ObservableCollection<PackItem> Items = new ObservableCollection<PackItem>();
        internal string Name = "Mein Brush Pack";
        internal string Resolution = "";
        internal int FormatIndex;

        internal int Add(string source, IEnumerable<BrushEntry> entries)
        {
            var pending = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var additions = entries.Select(entry => new PackItem(source, entry))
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
            return additions.Length;
        }

        internal void Remove(PackItem item)
        {
            if (!Items.Remove(item)) return;
            keys.Remove(item.Key);
            bytes -= item.ByteCount;
        }
    }
}
