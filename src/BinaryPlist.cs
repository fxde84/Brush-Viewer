using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BrushViewer
{
    // Navigate only the dictionary, array, UID and string fields used by Procreate.
    // Brush.archive also contains opaque engine settings which need no deserialization.
    internal sealed class BinaryPlist
    {
        private readonly byte[] data;
        private readonly int offsetTable, offsetSize, referenceSize, objectCount;
        internal readonly int Root;

        internal BinaryPlist(byte[] data)
        {
            this.data = data;
            if (data.Length < 40 || Encoding.ASCII.GetString(data, 0, 8) != "bplist00") throw Invalid();
            int trailer = data.Length - 32;
            offsetSize = data[trailer + 6];
            referenceSize = data[trailer + 7];
            objectCount = Number(trailer + 8, 8);
            Root = Number(trailer + 16, 8);
            offsetTable = Number(trailer + 24, 8);
            if (offsetSize < 1 || offsetSize > 8 || referenceSize < 1 || referenceSize > 8 ||
                objectCount < 1 || objectCount > 500000 || Root >= objectCount || offsetTable < 8 ||
                offsetTable + (long)objectCount * offsetSize > trailer) throw Invalid();
        }

        internal static InvalidDataException Invalid() { return new InvalidDataException(AppText.Get("ProcreateData")); }

        private int Number(int position, int size)
        {
            if (position < 0 || size < 1 || size > 8 || position > data.Length - size) throw Invalid();
            int result = 0;
            for (int i = 0; i < size; i++)
            {
                if (result > (Int32.MaxValue >> 8)) throw Invalid();
                result = (result << 8) | data[position + i];
            }
            return result;
        }

        private int Offset(int index)
        {
            if (index < 0 || index >= objectCount) throw Invalid();
            int offset = Number(offsetTable + index * offsetSize, offsetSize);
            if (offset < 8 || offset >= offsetTable) throw Invalid();
            return offset;
        }

        private int Contents(int index, int type, int stride, out int count)
        {
            int pos = Offset(index);
            int marker = data[pos++];
            if ((marker >> 4) != type) throw Invalid();
            count = marker & 15;
            if (count == 15)
            {
                if (pos >= offsetTable || (data[pos] >> 4) != 1 || (data[pos] & 15) > 3) throw Invalid();
                int size = 1 << (data[pos++] & 15);
                count = Number(pos, size);
                pos += size;
            }
            if (pos + (long)count * stride > offsetTable) throw Invalid();
            return pos;
        }

        internal string StringValue(int index)
        {
            int type = data[Offset(index)] >> 4;
            if (type != 5 && type != 6 && type != 7) throw Invalid();
            int count, stride = type == 6 ? 2 : 1;
            int pos = Contents(index, type, stride, out count);
            if (count > 4096) throw Invalid();
            return (type == 6 ? Encoding.BigEndianUnicode : Encoding.UTF8).GetString(data, pos, count * stride);
        }

        internal int Field(int dictionary, string name)
        {
            int count;
            int pos = Contents(dictionary, 13, 2 * referenceSize, out count);
            for (int i = 0; i < count; i++)
                if (StringValue(Number(pos + i * referenceSize, referenceSize)) == name)
                    return Number(pos + (count + i) * referenceSize, referenceSize);
            return -1;
        }

        internal List<string> SetOrder(out string name)
        {
            int objects = Field(Root, "$objects");
            int dictionary = objects < 0 ? Root : ResolveUid(objects, Field(Field(Root, "$top"), "root"));
            int field = Field(dictionary, "name");
            name = field < 0 ? null : StringValue(Dereference(objects, field));
            int array = Dereference(objects, Field(dictionary, "brushes"));
            if ((data[Offset(array)] >> 4) == 13) array = Field(array, "NS.objects");
            return StringArray(array, objects);
        }

        private int Dereference(int objects, int index)
        {
            return objects >= 0 && (data[Offset(index)] >> 4) == 8 ? ResolveUid(objects, index) : index;
        }

        private List<string> StringArray(int index, int objects)
        {
            int count;
            int pos = Contents(index, 10, referenceSize, out count);
            if (count > BrushPack.MaxTips) throw Invalid();
            var strings = new List<string>(count);
            for (int i = 0; i < count; i++) strings.Add(StringValue(Dereference(objects, Number(pos + i * referenceSize, referenceSize))));
            return strings;
        }

        private int ResolveUid(int objects, int uid)
        {
            int pos = Offset(uid);
            if ((data[pos] >> 4) != 8) throw Invalid();
            int index = Number(pos + 1, (data[pos] & 15) + 1);
            int count;
            int array = Contents(objects, 10, referenceSize, out count);
            if (index >= count) throw Invalid();
            return Number(array + index * referenceSize, referenceSize);
        }

        internal Dictionary<string, string> BrushFields()
        {
            int objects = Field(Root, "$objects");
            int brush = ResolveUid(objects, Field(Field(Root, "$top"), "root"));
            var result = new Dictionary<string, string>();
            foreach (var key in new[] { "name", "bundledShapePath", "bundledGrainPath" })
            {
                int field = Field(brush, key);
                if (field < 0) continue;
                string value = StringValue(ResolveUid(objects, field));
                if (!String.IsNullOrWhiteSpace(value) && value != "$null") result.Add(key, value);
            }
            return result;
        }
    }
}
