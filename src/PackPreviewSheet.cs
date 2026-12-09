using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Threading;
using Media = System.Windows.Media;

namespace BrushViewer
{
    internal static class PackPreviewSheet
    {
        private const int Columns = 5, Rows = 12, PerPage = Columns * Rows;
        private const int CardWidth = 216, CardHeight = 170, Gap = 12, Margin = 24, Header = 82;

        internal static int Pages(int count) { return (count + PerPage - 1) / PerPage; }

        internal static void Save(BrushTip[] tips, string title, string path, bool overwrite,
            CancellationToken cancellation, IProgress<int> progress)
        {
            if (tips.Length == 0) throw new InvalidDataException("Der Vorschaubogen benötigt mindestens eine Pinselspitze.");
            int pages = Pages(tips.Length);
            BrushImages.SaveOutput(path, overwrite, output =>
            {
                if (pages == 1) WritePage(output, tips, title, 0, pages, cancellation, progress);
                else
                {
                    using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true))
                    using (var buffer = new MemoryStream())
                    {
                        for (int page = 0; page < pages; page++)
                        {
                            buffer.SetLength(0);
                            buffer.Position = 0;
                            WritePage(buffer, tips, title, page, pages, cancellation, progress);
                            buffer.Position = 0;
                            string name = "Vorschaubogen-" + (page + 1).ToString("D3", CultureInfo.InvariantCulture) + ".png";
                            using (var entry = zip.CreateEntry(name, CompressionLevel.NoCompression).Open()) buffer.CopyTo(entry);
                        }
                    }
                }
                cancellation.ThrowIfCancellationRequested();
            });
        }

        private static void WritePage(Stream output, BrushTip[] tips, string title, int page, int pages,
            CancellationToken cancellation, IProgress<int> progress)
        {
            int start = page * PerPage, count = Math.Min(PerPage, tips.Length - start);
            int columns = Math.Min(Columns, Math.Max(2, tips.Length));
            int rows = (count + columns - 1) / columns;
            int width = 2 * Margin + columns * (CardWidth + Gap) - Gap;
            int height = Header + Margin + rows * (CardHeight + Gap) - Gap;
            using (var canvas = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            using (var graphics = Graphics.FromImage(canvas))
            using (var ink = new SolidBrush(Color.FromArgb(48, 36, 30)))
            using (var muted = new SolidBrush(Color.FromArgb(103, 83, 72)))
            using (var paper = new SolidBrush(Color.FromArgb(238, 231, 220)))
            using (var card = new SolidBrush(Color.FromArgb(255, 253, 248)))
            using (var heading = new Font("Georgia", 28, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var label = new Font("Segoe UI", 13, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var detail = new Font("Segoe UI", 12, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var text = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                graphics.Clear(Color.FromArgb(249, 245, 237));
                graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                graphics.PixelOffsetMode = PixelOffsetMode.Half;
                graphics.DrawString(title, heading, ink, new RectangleF(Margin, 13, width - 2 * Margin, 37), text);
                string subtitle = tips.Length == 1 ? "1 Pinselspitze" : tips.Length + " Pinselspitzen";
                if (pages > 1) subtitle += " · Seite " + (page + 1) + " von " + pages;
                graphics.DrawString(subtitle, detail, muted, Margin, 52);

                for (int i = 0; i < count; i++)
                {
                    cancellation.ThrowIfCancellationRequested();
                    var tip = tips[start + i];
                    int x = Margin + (i % columns) * (CardWidth + Gap);
                    int y = Header + (i / columns) * (CardHeight + Gap);
                    graphics.FillRectangle(card, x, y, CardWidth, CardHeight);
                    graphics.FillRectangle(paper, x + 7, y + 7, CardWidth - 14, 111);
                    DrawStamp(graphics, tip, x + CardWidth / 2, y + 62);
                    string name = (start + i + 1).ToString("D2", CultureInfo.InvariantCulture) + " · " + tip.Name;
                    graphics.DrawString(name, label, ink, new RectangleF(x + 9, y + 122, CardWidth - 18, 19), text);
                    graphics.DrawString(tip.Width + " × " + tip.Height + " px", detail, muted, x + 9, y + 144);
                }
                cancellation.ThrowIfCancellationRequested();
                canvas.Save(output, ImageFormat.Png);
                if (progress != null) progress.Report(start + count);
            }
        }

        private static void DrawStamp(Graphics graphics, BrushTip tip, int centerX, int centerY)
        {
            double scale = Math.Min(190.0 / tip.Width, 99.0 / tip.Height);
            int targetWidth = Math.Max(1, (int)Math.Round(tip.Width * scale));
            int targetHeight = Math.Max(1, (int)Math.Round(tip.Height * scale));
            var source = BrushImages.Render(tip, Math.Max(targetWidth, targetHeight), Media.Colors.Black);
            int width = source.PixelWidth, height = source.PixelHeight;
            using (var stamp = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            {
                var image = stamp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try
                {
                    byte[] pixels = new byte[width * height * 4];
                    source.CopyPixels(pixels, width * 4, 0);
                    Marshal.Copy(pixels, 0, image.Scan0, pixels.Length);
                }
                finally { stamp.UnlockBits(image); }
                graphics.DrawImage(stamp, new Rectangle(centerX - targetWidth / 2, centerY - targetHeight / 2, targetWidth, targetHeight),
                    0, 0, width, height, GraphicsUnit.Pixel);
            }
        }
    }
}
