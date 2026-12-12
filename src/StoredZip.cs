using System;
using System.IO;
using System.Text;

namespace BrushViewer
{
    // Framework 4.8 ZipArchive writes DEFLATE even with NoCompression. ORA requires
    // a STORED mimetype at the front. The other entries are already compressed PNGs
    // or small XML files. The pack's size/count limits fit in ordinary 32-bit ZIP.
    internal sealed class StoredZip : IDisposable
    {
        private readonly BinaryWriter output;
        private readonly MemoryStream directory = new MemoryStream();
        private readonly BinaryWriter central;
        private int count;
        private static readonly uint[] crcTable = CreateCrcTable();

        internal StoredZip(Stream stream)
        {
            output = new BinaryWriter(stream, Encoding.UTF8, true);
            central = new BinaryWriter(directory, Encoding.UTF8, true);
        }

        internal void Add(string path, byte[] bytes, int length)
        {
            byte[] name = Encoding.UTF8.GetBytes(path);
            ushort nameLength = checked((ushort)name.Length);
            uint offset = checked((uint)output.BaseStream.Position);
            uint crc = ~UpdateCrc(UInt32.MaxValue, bytes, length);

            output.Write(0x04034b50);
            WriteEntryFields(output, crc, length, nameLength);
            output.Write(name);
            output.Write(bytes, 0, length);

            central.Write(0x02014b50);
            central.Write((ushort)20); // ZIP version made by
            WriteEntryFields(central, crc, length, nameLength);
            central.Write((ushort)0); // comment length
            central.Write((ushort)0); // disk
            central.Write((ushort)0); // internal attributes
            central.Write(0);         // external attributes
            central.Write(offset);
            central.Write(name);
            count++;
        }

        private static void WriteEntryFields(BinaryWriter writer, uint crc, int size, ushort nameLength)
        {
            writer.Write((ushort)10);     // minimum ZIP version
            writer.Write((ushort)0x0800); // UTF-8 filenames
            writer.Write((ushort)0);      // STORED
            writer.Write((ushort)0);      // midnight
            writer.Write((ushort)0x21);   // 1980-01-01
            writer.Write(crc);
            writer.Write(size);
            writer.Write(size);
            writer.Write(nameLength);
            writer.Write((ushort)0);      // no extra field
        }

        internal void Finish()
        {
            uint offset = checked((uint)output.BaseStream.Position);
            central.Flush();
            directory.WriteTo(output.BaseStream);
            output.Write(0x06054b50);
            output.Write((ushort)0);
            output.Write((ushort)0);
            output.Write(checked((ushort)count));
            output.Write(checked((ushort)count));
            output.Write(checked((uint)directory.Length));
            output.Write(offset);
            output.Write((ushort)0);
        }

        internal static uint UpdateCrc(uint crc, byte[] bytes, int length, int offset = 0)
        {
            for (int i = offset; i < offset + length; i++) crc = (crc >> 8) ^ crcTable[(crc ^ bytes[i]) & 255];
            return crc;
        }

        private static uint[] CreateCrcTable()
        {
            var table = new uint[256];
            for (uint i = 0; i < table.Length; i++)
            {
                uint crc = i;
                for (int bit = 0; bit < 8; bit++)
                    crc = (crc & 1) == 0 ? crc >> 1 : (crc >> 1) ^ 0xedb88320;
                table[i] = crc;
            }
            return table;
        }

        public void Dispose()
        {
            central.Dispose();
            directory.Dispose();
            output.Dispose();
        }
    }
}
