using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BrushViewer
{
    // One byte budget across all open files. Keys never retain a library or a stream.
    internal sealed class AbrCache<T>
    {
        private sealed class Item
        {
            internal object Key;
            internal T Value;
            internal long Bytes;
        }

        private readonly Dictionary<object, LinkedListNode<Item>> lookup = new Dictionary<object, LinkedListNode<Item>>();
        private readonly LinkedList<Item> order = new LinkedList<Item>();
        private readonly long limit;
        internal long Bytes { get; private set; }

        internal AbrCache(long limit) { this.limit = limit; }

        internal T Get(object key, Func<T> load, Func<T, long> size)
        {
            // Serialize misses to avoid bursts of large temporary allocations while scrolling.
            lock (lookup)
            {
                LinkedListNode<Item> node;
                if (lookup.TryGetValue(key, out node))
                {
                    order.Remove(node);
                    order.AddFirst(node);
                    return node.Value.Value;
                }
                var value = load();
                long cost = size(value);
                if (cost > limit) return value;
                while (Bytes + cost > limit || order.Count >= 4096)
                {
                    var oldest = order.Last.Value;
                    Bytes -= oldest.Bytes;
                    lookup.Remove(oldest.Key);
                    order.RemoveLast();
                }
                lookup.Add(key, order.AddFirst(new Item { Key = key, Value = value, Bytes = cost }));
                Bytes += cost;
                return value;
            }
        }

        internal void Clear()
        {
            lock (lookup) { lookup.Clear(); order.Clear(); Bytes = 0; }
        }
    }

    internal sealed class AbrMask : IPixelSource
    {
        internal static readonly AbrCache<byte[]> Originals = new AbrCache<byte[]>(96L << 20);
        internal static readonly AbrCache<BitmapSource> Previews = new AbrCache<BitmapSource>(48L << 20);
        private readonly object key = new object();
        private readonly string path;
        private readonly long length, modified;
        private readonly Func<Stream, byte[]> decode;
        private readonly int number;
        internal Action<string> Report;

        internal AbrMask(string path, long length, long modified, int number, Func<Stream, byte[]> decode)
        {
            this.path = path;
            this.length = length;
            this.modified = modified;
            this.number = number;
            this.decode = decode;
        }

        private void Check()
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length != length || info.LastWriteTimeUtc.Ticks != modified)
                throw Changed(path);
        }

        internal static IOException Changed(string path)
        {
            return new IOException(AppText.Get("AbrReload", Path.GetFileName(path)));
        }

        public byte[] Pixels()
        {
            Check();
            return Originals.Get(key, () =>
            {
                using (var file = File.OpenRead(path))
                {
                    Check();
                    try { return decode(file); }
                    catch (InvalidDataException ex)
                    {
                        throw new InvalidDataException(AppText.Get("AbrSkipped", number, ex.Message), ex);
                    }
                }
            }, bytes => bytes.LongLength);
        }

        internal static BitmapSource Thumbnail(BrushTip tip, int edge)
        {
            var mask = (AbrMask)(tip.ColorSource ?? tip.MaskSource);
            try
            {
                mask.Check();
                return Previews.Get(Tuple.Create(mask.key, edge), () => BrushImages.Render(tip, edge, Colors.Black),
                    image => 4L * image.PixelWidth * image.PixelHeight);
            }
            catch (Exception ex)
            {
                // Async WPF bindings would otherwise swallow the source error.
                var report = mask.Report;
                if (report == null) throw;
                report(ex.Message);
                return null;
            }
        }

        internal static void Clear() { Previews.Clear(); Originals.Clear(); }
    }
}
