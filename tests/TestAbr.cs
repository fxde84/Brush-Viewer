using System;
using System.IO;
using System.Linq;
using System.Text;
using BrushViewer;

// Small, self-contained files with known dimensions, masks and row encodings.
// The optional command-line arguments are read-only smoke tests on real ABR files.
internal static class TestAbr
{
    private static readonly byte[] Pixels = { 0, 0, 0, 255, 17, 91, 128, 200 };
    private static readonly byte[] Packed = { 0, 5, 0, 5, 128, 254, 0, 0, 255, 3, 17, 91, 128, 200 };
    private const string Name = "Körnige Spitze";

    private static int Main(string[] paths)
    {
        string temporary = Path.GetTempFileName();
        try
        {
            foreach (int version in new[] { 1, 2 })
            {
                foreach (bool compressed in new[] { false, true })
                {
                    File.WriteAllBytes(temporary, Legacy(version, compressed));
                    var library = AbrReader.Read(temporary);
                    Check(library.Brushes.Count == 1, "Legacy brush count");
                    CheckMask(library.Brushes[0], Pixels);
                    if (version == 2) Check(library.Brushes[0].Name == Name, "Unicode name in ABR v2");
                }
            }

            foreach (int version in new[] { 6, 7, 9, 10 })
            {
                foreach (int subversion in new[] { 1, 2 })
                {
                    File.WriteAllBytes(temporary, Modern(version, subversion,
                        Sample(subversion, 8, 0, Pixels), Sample(subversion, 8, 1, Packed)));
                    var library = AbrReader.Read(temporary);
                    Check(library.Brushes.Count == 2, "Modern sample count and alignment");
                    foreach (var tip in library.Brushes) CheckMask(tip, Pixels);
                }
            }

            byte[] sixteen = Bytes(w => {
                foreach (int value in new[] { 0, 4096, 8192, 12288, 16384, 20480, 24576, 32768 })
                    Big16(w, value);
            });
            File.WriteAllBytes(temporary, Modern(7, 2, Sample(2, 16, 0, sixteen)));
            var deep = AbrReader.Read(temporary);
            Check(deep.Brushes.Count == 1, "16-bit sampled brush");
            var expected = new[] { 0, 32, 64, 96, 128, 159, 191, 255 };
            byte[] alpha = deep.Brushes[0].Alpha;
            Check(alpha.Length == expected.Length, "16-bit mask size");
            for (int i = 0; i < expected.Length; i++)
                Check(Math.Abs(alpha[i] - expected[i]) <= 1, "16-bit alpha at " + i);

            byte[] binaryPixels = { 255, 0, 255, 0, 0, 255, 0, 255 };
            byte[] binaryRaw = { 160, 80 };
            byte[] binaryPacked = { 0, 2, 0, 2, 0, 160, 0, 80 };
            File.WriteAllBytes(temporary, Modern(6, 1, Sample(1, 1, 0, binaryRaw), Sample(1, 1, 1, binaryPacked)));
            var binary = AbrReader.Read(temporary);
            Check(binary.Brushes.Count == 2, "Two 1-bit samples");
            foreach (var tip in binary.Brushes) CheckMask(tip, binaryPixels);

            File.WriteAllBytes(temporary, Modern(6, 2, Sample(2, 32, 0, new byte[32]), Sample(2, 8, 0, Pixels)));
            var mixed = AbrReader.Read(temporary);
            Check(mixed.Brushes.Count == 1 && mixed.Warnings.Count > 0, "One unsupported entry and one usable sample");
            CheckMask(mixed.Brushes[0], Pixels);

            byte[] good = Modern(6, 2, Sample(2, 8, 0, Pixels));
            File.WriteAllBytes(temporary, good.Take(good.Length / 2).ToArray());
            CheckRejected(temporary, "Incomplete sample");
            File.WriteAllBytes(temporary, new byte[] { 0, 99, 0, 1 });
            CheckRejected(temporary, "Unknown version");
            Console.WriteLine("OK: 4 legacy, 8 modern multi-sample, 1 high-depth, 1 binary, 1 mixed and 2 rejected ABR files.");

            CheckIndexed(temporary);
            foreach (string path in paths)
            {
                var library = AbrReader.Read(path);
                Check(library.Brushes.Count > 0, "No brush tips in " + Path.GetFileName(path));
                foreach (var tip in library.Brushes)
                {
                    Check(tip.Width > 0 && tip.Height > 0 && tip.Alpha.LongLength == (long)tip.Width * tip.Height,
                        "Unexpected size in " + Path.GetFileName(path));
                }
                Console.WriteLine("{0}: {1} brush tips, {2} warnings, first tip: {3} ({4} x {5}).",
                    Path.GetFileName(path), library.Brushes.Count, library.Warnings.Count,
                    library.Brushes[0].Name, library.Brushes[0].Width, library.Brushes[0].Height);
                foreach (var warning in library.Warnings.Take(2)) Console.WriteLine("  " + warning);
            }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
        finally { File.Delete(temporary); }
    }

    private static void CheckMask(BrushTip tip, byte[] expected)
    {
        Check(tip.Width == 4 && tip.Height == 2, "Rectangular brush dimensions");
        Check(tip.Alpha.SequenceEqual(expected), "Alpha values and row order");
        Check(!String.IsNullOrWhiteSpace(tip.Name), "Brush name");
    }

    private static void CheckRejected(string path, string description)
    {
        try
        {
            var result = AbrReader.Read(path);
            Check(result.Brushes.Count == 0 && result.Warnings.Count != 0, description);
        }
        catch (InvalidDataException) { }
        catch (EndOfStreamException) { }
        catch (NotSupportedException) { }
    }

    // Each run represents 128 pixels. Two GiB of logical pixels fit into
    // about 33 MiB on disk and no expanded array is needed to build the fixture.
    private static byte[] Solid(int width, int height, byte value)
    {
        return Bytes(w => {
            w.Write((byte)0);
            w.Write(new byte[264]);
            Big32(w, 0); Big32(w, 0); Big32(w, height); Big32(w, width);
            Big16(w, 8);
            int runs = width % 128 == 0 ? width / 128 : 0;
            w.Write((byte)(runs == 0 ? 0 : 1));
            if (runs == 0) { w.Write(new byte[width * height]); return; }
            for (int y = 0; y < height; y++) Big16(w, 2 * runs);
            for (int i = 0; i < height * runs; i++) { w.Write((byte)129); w.Write(value); }
        });
    }

    private static void CheckIndexed(string file)
    {
        AbrMask.Clear();
        var solid = Solid(4096, 4096, 37);
        long limit = BrushPack.MaxBytes;
        foreach (long delta in new long[] { -1, 0, 1, limit, 3 * limit })
        {
            var samples = Enumerable.Repeat(solid, (int)((limit + delta) >> 24)).ToList();
            if (delta == -1)
            {
                samples.Add(Solid(4096, 4095, 37));
                samples.Add(Solid(4095, 1, 0));
            }
            if (delta == 1) samples.Add(Solid(1, 1, 0));
            File.WriteAllBytes(file, Modern(10, 2, samples.ToArray()));
            var lib = AbrReader.Read(file);
            Check(lib.Warnings.Count == 0 && lib.Brushes.Count == samples.Count, "complete large index");
            Check(lib.Brushes.Sum(t => t.PixelBytes) == limit + delta &&
                lib.Brushes.Sum(t => t.ResidentBytes) == 0 && AbrMask.Originals.Bytes == 0, "lazy budget");
            if (delta == 3 * limit)
            {
                var entries = lib.Brushes.Select((tip, index) => new BrushEntry(tip, index, 0, file, false, null));
                try { new BrushPack().Add(entries); throw new Exception("Oversized pack accepted"); }
                catch (InvalidOperationException) { }
                Check(AbrMask.Originals.Bytes == 0, "pack limit before allocation");
                foreach (int i in new int[] { 127, 64, 0 })
                    Check(lib.Brushes[i].Alpha[16777215] == 37, "random access");
                var pack = new BrushPack();
                pack.Add(entries.Take(1));
                var cached = lib.Brushes[0];
                var stamp = File.GetLastWriteTimeUtc(file);
                using (var output = File.Open(file, FileMode.Open, FileAccess.Write, FileShare.None))
                {
                    output.Position = output.Length - 1 - ((4 - solid.Length % 4) % 4);
                    output.WriteByte(46);
                }
                File.SetLastWriteTimeUtc(file, stamp.AddMinutes(1));
                try { var stale = cached.Alpha; throw new Exception("Stale cache"); }
                catch (IOException) { }
                File.SetLastWriteTimeUtc(file, stamp);
                AbrMask.Clear();
                try { var changed = lib.Brushes.Last().Alpha; throw new Exception("Changed block"); }
                catch (IOException) { }
                File.Delete(file);
                try { var missing = cached.Alpha; throw new Exception("Missing source"); }
                catch (IOException) { }
                Check(pack.Items[0].Tip.Alpha[0] == 37, "pack survives missing source");
            }
        }
        var invalid = (byte[])Packed.Clone();
        invalid[5] = 129;
        File.WriteAllBytes(file, Modern(10, 2, Sample(2, 8, 1, invalid), Sample(2, 8, 0, Pixels)));
        var partial = AbrReader.Read(file);
        Check(partial.Warnings.Count == 1 && partial.Brushes.Count == 1, "damaged PackBits run");
        CheckMask(partial.Brushes[0], Pixels);
        try { AbrReader.Read(file, new System.Threading.CancellationToken(true)); throw new Exception("Cancellation"); }
        catch (OperationCanceledException) { }
        var cache = new AbrCache<byte[]>(8);
        int reads = 0;
        Func<byte[]> load = () => { reads++; return new byte[4]; };
        foreach (int key in new[] { 1, 2, 1, 3, 1, 2 }) cache.Get(key, load, b => b.Length);
        Check(reads == 4 && cache.Bytes == 8, "least recently used eviction");
        cache.Clear();
        Check(cache.Bytes == 0, "cache release");
        Console.WriteLine("OK: indexed ABR up to 2 GiB, corruption, source changes, cancellation, pack and cache.");
    }

    private static byte[] Legacy(int version, bool compressed)
    {
        byte[] record = Bytes(w => {
            Big32(w, 0);
            Big16(w, 25);
            if (version == 2)
            {
                Big32(w, Name.Length + 1);
                w.Write(Encoding.BigEndianUnicode.GetBytes(Name + "\0"));
            }
            w.Write((byte)1);
            foreach (int value in new[] { 9, 7, 11, 11 }) Big16(w, value);
            MaskHeader(w, 8, compressed ? 1 : 0);
            w.Write(compressed ? Packed : Pixels);
        });
        return Bytes(w => {
            Big16(w, version);
            Big16(w, 1);
            Big16(w, 2);
            Big32(w, record.Length);
            w.Write(record);
        });
    }

    private static byte[] Sample(int subversion, int depth, int compression, byte[] data)
    {
        return Bytes(w => {
            const string id = "fd2bb07c-7c61-40b5-9026-678dc77acf72";
            w.Write((byte)id.Length);
            w.Write(Encoding.ASCII.GetBytes(id));
            w.Write(new byte[subversion == 1 ? 10 : 264]);
            MaskHeader(w, depth, compression);
            w.Write(data);
        });
    }

    private static void MaskHeader(BinaryWriter w, int depth, int compression)
    {
        foreach (int value in new[] { 9, 7, 11, 11 }) Big32(w, value);
        Big16(w, depth);
        w.Write((byte)compression);
    }

    private static byte[] Modern(int version, int subversion, params byte[][] records)
    {
        byte[] samples = Bytes(w => {
            foreach (byte[] record in records)
            {
                Big32(w, record.Length);
                w.Write(record);
                w.Write(new byte[(4 - record.Length % 4) % 4]);
            }
        });
        return Bytes(w => {
            Big16(w, version);
            Big16(w, subversion);
            w.Write(Encoding.ASCII.GetBytes("8BIMtest"));
            Big32(w, 4);
            w.Write(new byte[4]);
            w.Write(Encoding.ASCII.GetBytes("8BIMsamp"));
            Big32(w, samples.Length);
            w.Write(samples);
        });
    }

    private static byte[] Bytes(Action<BinaryWriter> write)
    {
        using (var buffer = new MemoryStream())
        using (var writer = new BinaryWriter(buffer))
        {
            write(writer);
            return buffer.ToArray();
        }
    }

    private static void Big16(BinaryWriter w, int value)
    {
        w.Write((byte)(value >> 8));
        w.Write((byte)value);
    }

    private static void Big32(BinaryWriter w, int value)
    {
        Big16(w, value >> 16);
        Big16(w, value);
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception("Test failed: " + message);
    }
}
