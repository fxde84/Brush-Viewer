using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace BrushViewer
{
    // Framework 4.8 exposes ZIP entries in central-directory order but does not
    // verify their CRC when reading. Verify opaque files as well as decoded images.
    internal static class ZipChecksums
    {
        internal static Dictionary<ZipArchiveEntry, uint> Read(Stream file, ZipArchive archive)
        {
            var entries = archive.Entries;
            var sums = new Dictionary<ZipArchiveEntry, uint>();
            using (var reader = new BinaryReader(file, Encoding.UTF8, true))
            {
                int size = (int)Math.Min(file.Length, UInt16.MaxValue + 22);
                file.Position = file.Length - size;
                byte[] tail = reader.ReadBytes(size);
                int end = size - 22;
                while (end >= 0 && (BitConverter.ToUInt32(tail, end) != 0x06054b50 ||
                    BitConverter.ToUInt16(tail, end + 20) != size - end - 22)) end--;
                if (end < 0) throw BinaryPlist.Invalid();

                long directory = BitConverter.ToUInt32(tail, end + 16);
                if (directory == UInt32.MaxValue)
                {
                    long locator = file.Length - size + end - 20;
                    if (locator < 0) throw BinaryPlist.Invalid();
                    file.Position = locator;
                    if (reader.ReadUInt32() != 0x07064b50) throw BinaryPlist.Invalid();
                    reader.ReadUInt32();
                    long record = reader.ReadInt64();
                    if (record < 0 || record > locator - 56) throw BinaryPlist.Invalid();
                    file.Position = record;
                    if (reader.ReadUInt32() != 0x06064b50) throw BinaryPlist.Invalid();
                    file.Position = record + 48;
                    directory = reader.ReadInt64();
                }
                if (directory < 0 || directory > file.Length) throw BinaryPlist.Invalid();
                file.Position = directory;
                foreach (var entry in entries)
                {
                    if (reader.ReadUInt32() != 0x02014b50) throw BinaryPlist.Invalid();
                    file.Position += 12;
                    sums.Add(entry, reader.ReadUInt32());
                    file.Position += 8;
                    int variable = reader.ReadUInt16() + reader.ReadUInt16() + reader.ReadUInt16();
                    file.Position += 12 + variable;
                }
            }
            return sums;
        }
    }
}
