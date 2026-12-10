using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;

namespace BrushViewer
{
    internal enum PackFormat { Zip, Abr, Gih, Ora }

    internal static class BrushPackFiles
    {
        internal static void Save(BrushTip[] tips, string name, string path, PackFormat format, BrushImageFormat imageFormat,
            int edge, bool overwrite, CancellationToken cancellation, IProgress<int> progress)
        {
            int cellWidth, cellHeight;
            Validate(tips, format, imageFormat, edge, out cellWidth, out cellHeight);
            cancellation.ThrowIfCancellationRequested();
            BrushImages.SaveOutput(path, overwrite, output =>
            {
                if (format == PackFormat.Zip)
                    WriteZip(output, tips, imageFormat, edge, cancellation, progress);
                else if (format == PackFormat.Ora)
                    OpenRaster.Write(output, name, tips, edge, cellWidth, cellHeight, cancellation, progress);
                else
                    WriteBrushFile(output, tips, name, format, edge, cellWidth, cellHeight, cancellation, progress);
                cancellation.ThrowIfCancellationRequested();
            });
        }

        private static void Validate(BrushTip[] tips, PackFormat format, BrushImageFormat imageFormat, int edge,
            out int cellWidth, out int cellHeight)
        {
            if (tips.Length == 0 || tips.Length > BrushPack.MaxTips)
                throw new InvalidDataException(AppText.Get("PackTipLimit"));
            cellWidth = cellHeight = 1;
            long bytes = 0;
            foreach (var tip in tips)
            {
                int width, height;
                BrushScaling.Dimensions(tip, edge, out width, out height);
                if ((format == PackFormat.Gih || (format == PackFormat.Zip && imageFormat == BrushImageFormat.Gbr)) &&
                    Math.Max(width, height) > GimpBrushes.MaxGimpAxis)
                    throw new InvalidDataException(AppText.Get("GihAxisLimit"));
                if (format == PackFormat.Abr && (tip.Bgra != null || tip.Spacing < 1 || tip.Spacing > UInt16.MaxValue))
                    throw new InvalidDataException(AppText.Get("AbrExportMaskLimit"));
                cellWidth = Math.Max(cellWidth, width);
                cellHeight = Math.Max(cellHeight, height);
                bytes += (long)width * height * (tip.Bgra == null ? 1 : 4);
            }
            if (format != PackFormat.Zip && bytes > BrushPack.MaxBytes)
                throw new InvalidDataException(AppText.Get("PackScaledLimit"));
        }

        private static void WriteZip(Stream output, BrushTip[] tips, BrushImageFormat format, int edge,
            CancellationToken cancellation, IProgress<int> progress)
        {
            string scratch = Path.Combine(Path.GetTempPath(), "FXBrushViewer-" + Guid.NewGuid().ToString("N") + ".tmp");
            // Some bitmap encoders need a seekable stream. Reuse a single on-disk buffer.
            using (var buffer = new FileStream(scratch, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.DeleteOnClose))
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true))
            {
                string numbering = "D" + Math.Max(3, tips.Length.ToString(CultureInfo.InvariantCulture).Length);
                for (int i = 0; i < tips.Length; i++)
                {
                    cancellation.ThrowIfCancellationRequested();
                    var scaled = BrushScaling.Resize(tips[i], edge, cancellation);
                    buffer.SetLength(0);
                    buffer.Position = 0;
                    BrushImages.WriteImage(scaled, buffer, format);
                    string filename = (i + 1).ToString(numbering, CultureInfo.InvariantCulture) + " - " +
                        BrushImages.SafeName(scaled.Name) + BrushImages.Extension(format);
                    buffer.Position = 0;
                    using (var entry = zip.CreateEntry(filename, CompressionLevel.Fastest).Open()) buffer.CopyTo(entry);
                    if (progress != null) progress.Report(i + 1);
                }
            }
        }

        private static void WriteBrushFile(Stream output, BrushTip[] tips, string name, PackFormat format, int edge,
            int cellWidth, int cellHeight, CancellationToken cancellation, IProgress<int> progress)
        {
            if (format == PackFormat.Gih)
            {
                string header = String.Format(CultureInfo.InvariantCulture,
                    "{0}\n{1} ncells:{1} cellwidth:{2} cellheight:{3} step:{4} dim:1 cols:1 rows:1 placement:constant rank0:{1} sel0:incremental\n",
                    BrushImages.SafeName(name), tips.Length, cellWidth, cellHeight, tips[0].Spacing);
                byte[] bytes = Encoding.UTF8.GetBytes(header);
                output.Write(bytes, 0, bytes.Length);
            }
            else
            {
                Write16(output, 2);
                Write16(output, tips.Length);
            }

            for (int i = 0; i < tips.Length; i++)
            {
                cancellation.ThrowIfCancellationRequested();
                var scaled = BrushScaling.Resize(tips[i], edge, cancellation);
                if (format == PackFormat.Gih) GimpBrushes.WriteGbr(output, scaled);
                else WriteAbrSample(output, scaled);
                if (progress != null) progress.Report(i + 1);
            }
        }

        private static void WriteAbrSample(Stream stream, BrushTip tip)
        {
            string name = String.IsNullOrWhiteSpace(tip.Name) ? AppText.Get("FallbackBrush") : tip.Name.Replace('\0', ' ');
            if (name.Length > 255) name = name.Substring(0, Char.IsHighSurrogate(name[254]) ? 254 : 255);
            byte[] unicode = Encoding.BigEndianUnicode.GetBytes(name + '\0');
            Write16(stream, 2); // Sampled brush in a legacy ABR v2 collection.
            Write32(stream, checked(38 + unicode.Length + tip.Alpha.Length));
            Write32(stream, 0);
            Write16(stream, tip.Spacing);
            Write32(stream, unicode.Length / 2);
            stream.Write(unicode, 0, unicode.Length);
            stream.WriteByte(1);
            Write16(stream, 0); Write16(stream, 0); Write16(stream, tip.Height); Write16(stream, tip.Width);
            Write32(stream, 0); Write32(stream, 0); Write32(stream, tip.Height); Write32(stream, tip.Width);
            Write16(stream, 8);
            stream.WriteByte(0);
            stream.Write(tip.Alpha, 0, tip.Alpha.Length);
        }

        private static void Write16(Stream stream, int value)
        {
            stream.WriteByte((byte)(value >> 8));
            stream.WriteByte((byte)value);
        }

        private static void Write32(Stream stream, int value)
        {
            Write16(stream, value >> 16);
            Write16(stream, value);
        }
    }
}
