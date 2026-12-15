using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;

namespace BrushViewer
{
    internal static class KritaExport
    {
        internal const int MaxEmbedded = 12 * 1024 * 1024 - 8192;
        private const string Mime = "application/x-krita-resourcebundle";
        private const string Manifest = "urn:oasis:names:tc:opendocument:xmlns:manifest:1.0";

        internal static void Save(KritaPlan[] plans, string path, bool bundle, bool overwrite, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (plans.Length == 0 || (!bundle && plans.Length != 1) || plans.Any(p => !p.Available) ||
                !String.Equals(Path.GetExtension(path), bundle ? ".bundle" : ".kpp", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(AppText.Get("ConvertBlocked"));
            var sources = plans.GroupBy(p => p.Brush.SourcePath, StringComparer.OrdinalIgnoreCase);
            foreach (var group in sources)
            {
                token.ThrowIfCancellationRequested();
                if (String.Equals(Path.GetFullPath(path), Path.GetFullPath(group.Key), StringComparison.OrdinalIgnoreCase))
                    throw new IOException(AppText.Get("ConvertBlocked"));
                using (var file = File.OpenRead(group.Key))
                {
                    string hash = BrushFiles.Fingerprint(file, token);
                    if (group.Any(p => p.Brush.Fingerprint != hash))
                        throw new IOException(AppText.Get("ConvertReload", Path.GetFileName(group.Key)));
                }
            }
            // Masks are charged per use. Bundle patterns are shared by the reader.
            var papers = plans.Select(p => p.Paper).Where(t => t != null).Distinct().ToArray();
            if ((!bundle && plans[0].EmbeddedBytes > MaxEmbedded) ||
                plans.Length * 2 + plans.Count(p => p.Second != null) + papers.Length + 4 > BrushPack.MaxTips ||
                papers.Sum(t => t.PixelBytes) + plans.Sum(p => p.MaskBytes + 200 * 200 * 4) >= BrushPack.MaxBytes)
                throw Limit();
            BrushImages.SaveOutput(path, overwrite, output =>
            {
                if (bundle) WriteBundle(output, plans, token);
                else
                {
                    byte[] data = plans[0].Computed ? null : MaskData(plans[0].Mask);
                    var second = plans[0].SecondTip;
                    byte[] extra = second == null ? null : second == plans[0].Mask ? data : MaskData(second);
                    string secondId = extra == null ? null : Id(extra);
                    string primaryId = data == null ? null : Id(data);
                    byte[] paper = plans[0].Paper == null ? null : PaperData(plans[0].Paper);
                    byte[] preset = Preset(plans[0], primaryId, data, secondId, secondId == primaryId ? null : extra,
                        paper == null ? null : Id(paper), paper);
                    output.Write(preset, 0, preset.Length);
                }
                token.ThrowIfCancellationRequested();
            });
        }

        private static InvalidDataException Limit() { return new InvalidDataException(AppText.Get("ConvertLimit")); }

        private static string MaskName(BrushTip mask)
        {
            using (var hash = SHA256.Create())
                return "FX " + mask.Width + "x" + mask.Height + " " +
                    BitConverter.ToString(hash.ComputeHash(mask.Alpha), 0, 10).Replace("-", "");
        }

        private static byte[] MaskData(BrushTip mask)
        {
            // Fixed header: spacing and display name belong to the preset, not the shared GBR.
            using (var stream = new MemoryStream())
            {
                GimpBrushes.WriteGbr(stream, new BrushTip {
                    Width = mask.Width, Height = mask.Height, Name = MaskName(mask), Alpha = mask.Alpha });
                return stream.ToArray();
            }
        }

        // Krita identifies resources by MD5 in both container formats.
        private static string Id(byte[] data)
        {
            using (var md5 = MD5.Create())
                return BitConverter.ToString(md5.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
        }

        private static byte[] PaperData(BrushTip paper)
        {
            using (var stream = new MemoryStream())
            {
                BrushImages.WriteImage(paper, stream, BrushImageFormat.Png);
                return stream.ToArray();
            }
        }

        private static string PaperName(string id) { return "fx" + id + ".png"; }

        private static string FileName(string id) { return "fx" + id + ".gbr"; }

        private static void WriteBundle(Stream output, KritaPlan[] plans, CancellationToken token)
        {
            var ids = new Dictionary<BrushTip, string>();
            var included = new HashSet<string>();
            var manifest = new StringBuilder();
            using (var zip = new StoredZip(output))
            {
                Add(zip, "mimetype", Mime);
                Add(zip, "meta.xml", "<meta:meta xmlns:meta=\"urn:oasis:names:tc:opendocument:xmlns:meta:1.0\">" +
                    "<meta:generator>FX Brush Viewer</meta:generator><meta:bundle-version>1</meta:bundle-version></meta:meta>");
                using (var xml = XmlWriter.Create(manifest, new XmlWriterSettings { OmitXmlDeclaration = true }))
                {
                    xml.WriteStartElement("manifest", "manifest", Manifest);
                    xml.WriteAttributeString("manifest", "version", Manifest, "1.2");
                    Entry(xml, Mime, "/", null);
                    foreach (var p in plans)
                    {
                        token.ThrowIfCancellationRequested();
                        foreach (var tip in new[] { p.Mask, p.SecondTip })
                        {
                            if (tip == null || ids.ContainsKey(tip)) continue;
                            var bytes = MaskData(tip);
                            string brushId = Id(bytes);
                            ids.Add(tip, brushId);
                            if (included.Add(brushId))
                            {
                                string file = "brushes/" + FileName(brushId);
                                zip.Add(file, bytes, bytes.Length);
                                Entry(xml, "brushes", file, brushId);
                            }
                        }
                        string paperId = null;
                        if (p.Paper != null && !ids.TryGetValue(p.Paper, out paperId))
                        {
                            var bytes = PaperData(p.Paper);
                            paperId = Id(bytes);
                            ids.Add(p.Paper, paperId);
                            string file = "patterns/" + PaperName(paperId);
                            if (included.Add(file))
                            {
                                zip.Add(file, bytes, bytes.Length);
                                Entry(xml, "patterns", file, paperId);
                            }
                        }
                        var data = Preset(p, p.Mask == null ? null : ids[p.Mask], null,
                            p.SecondTip == null ? null : ids[p.SecondTip], null, paperId, null);
                        string key = Id(data);
                        string member = "paintoppresets/fx" + key + ".kpp";
                        zip.Add(member, data, data.Length);
                        Entry(xml, "paintoppresets", member, key);
                        if (output.Position >= BrushPack.MaxBytes) throw Limit();
                    }
                    xml.WriteEndElement();
                }
                if (manifest.Length > 4 * 1024 * 1024) throw Limit();
                Add(zip, "META-INF/manifest.xml", manifest.ToString());
                zip.Finish();
                if (output.Position >= BrushPack.MaxBytes) throw Limit();
            }
        }

        private static void Entry(XmlWriter xml, string type, string path, string id)
        {
            xml.WriteStartElement("manifest", "file-entry", Manifest);
            xml.WriteAttributeString("manifest", "media-type", Manifest, type);
            xml.WriteAttributeString("manifest", "full-path", Manifest, path);
            if (id != null) xml.WriteAttributeString("manifest", "md5sum", Manifest, id);
            xml.WriteEndElement();
        }

        private static void Add(StoredZip zip, string file, string value)
        {
            byte[] data = Encoding.UTF8.GetBytes(value);
            zip.Add(file, data, data.Length);
        }

        private static void Param(XmlWriter xml, string key, string value, bool text = false)
        {
            xml.WriteStartElement("param");
            xml.WriteAttributeString("name", key);
            xml.WriteAttributeString("type", text ? "string" : "internal");
            xml.WriteString(value);
            xml.WriteEndElement();
        }

        private static string BrushDefinition(BrushTip tip, string id, double angle, double spacing,
            double diameter, double ratio, double fade)
        {
            double radians = angle * Math.PI / 180;
            if (tip == null)
            {
                // Both fade axes follow ABR hardness. The two engines use different edge profiles.
                return String.Format(CultureInfo.InvariantCulture,
                    "<Brush type=\"auto_brush\" spacing=\"{0:R}\" angle=\"{1:R}\" useAutoSpacing=\"0\" " +
                    "autoSpacingCoeff=\"1\" randomness=\"0\" density=\"1\" BrushVersion=\"2\">" +
                    "<MaskGenerator type=\"circle\" id=\"default\" spikes=\"2\" antialiasEdges=\"1\" " +
                    "diameter=\"{2:R}\" ratio=\"{3:R}\" hfade=\"{4:R}\" vfade=\"{4:R}\"/></Brush>",
                    spacing / 100, radians, diameter, ratio, fade);
            }
            return String.Format(CultureInfo.InvariantCulture,
                    "<Brush type=\"gbr_brush\" filename=\"{0}\" md5sum=\"{1}\" spacing=\"{2:R}\" angle=\"{3:R}\" scale=\"{4:R}\" " +
                    "useAutoSpacing=\"0\" autoSpacingCoeff=\"1\" brushApplication=\"0\" BrushVersion=\"2\" ColorAsMask=\"1\"/>",
                    FileName(id), id, spacing / 100, radians,
                    diameter / Math.Max(tip.Width, tip.Height));
        }

        private static string Sensor(string id, double floor, double ceiling, bool child = false)
        {
            return String.Format(CultureInfo.InvariantCulture,
                "<{3} id=\"{0}\"><curve>0,{1:R};1,{2:R};</curve></{3}>",
                id, floor, ceiling, child ? "ChildSensor" : "params");
        }

        private static void Dynamics(XmlWriter xml, KritaPlan p)
        {
            Param(xml, "FlowUseCurve", "false");
            Param(xml, "PressureFlow", "false");
            Param(xml, "PressureOpacity", XmlConvert.ToString(p.OpacityPressure));
            Param(xml, "OpacityUseCurve", XmlConvert.ToString(p.OpacityPressure));
            Param(xml, "OpacityUseSameCurve", "false");
            Param(xml, "OpacitySensor", Sensor("pressure", p.OpacityFloor, 1), true);

            bool size = p.SizePressure || p.SizeRandom > 0;
            Param(xml, "PressureSize", XmlConvert.ToString(size));
            Param(xml, "SizeUseCurve", XmlConvert.ToString(size));
            Param(xml, "SizeUseSameCurve", "false");
            string sensor = Sensor("pressure", p.SizeFloor, 1);
            if (p.SizeRandom > 0)
                sensor = p.SizePressure
                    ? "<params id=\"sensorslist\">" + Sensor("pressure", p.SizeFloor, 1, true) +
                      Sensor("fuzzy", 1 - p.SizeRandom, 1, true) + "</params>"
                    : Sensor("fuzzy", 1 - p.SizeRandom, 1);
            Param(xml, "SizeSensor", sensor, true);

            if (p.Rotation > 0)
            {
                Param(xml, "PressureRotation", "true");
                Param(xml, "RotationUseCurve", "true");
                Param(xml, "RotationUseSameCurve", "false");
                Param(xml, "RotationValue", "1");
                Param(xml, "RotationSensor", Sensor("fuzzy", (1 - p.Rotation) / 2, (1 + p.Rotation) / 2), true);
            }
            if (p.Scatter > 0)
            {
                // Scatter already randomizes the offset. A second sensor would modulate it.
                Param(xml, "PressureScatter", "true");
                Param(xml, "ScatterUseCurve", "false");
                Param(xml, "ScatterValue", XmlConvert.ToString(p.Scatter));
                Param(xml, "Scattering/AxisX", XmlConvert.ToString(p.BothAxes));
                Param(xml, "Scattering/AxisY", "true");
            }
        }

        private static void Masking(XmlWriter xml, KritaPlan p, string id)
        {
            var m = p.Second;
            const string prefix = "MaskingBrush/Preset/";
            Param(xml, "PaintOpAction", "2"); // Wash
            Param(xml, "MaskingBrush/Enabled", "true");
            Param(xml, "MaskingBrush/MaskingCompositeOp", m.Mode, true);
            Param(xml, "MaskingBrush/UseMasterSize", "true");
            Param(xml, "MaskingBrush/MasterSizeCoeff", XmlConvert.ToString(m.Diameter / p.Diameter));
            Param(xml, prefix + "paintop", "paintbrush", true);
            Param(xml, prefix + "brush_definition", BrushDefinition(m.Tip, id, m.Angle, m.Spacing,
                m.Diameter, m.Ratio, m.Fade), true);
            foreach (string option in new[] { "Opacity", "Flow", "Size" })
            {
                Param(xml, prefix + option + "Value", "1");
                Param(xml, prefix + "Pressure" + option, "false");
                Param(xml, prefix + option + "UseCurve", "false");
            }
            if (m.Scatter > 0)
            {
                Param(xml, prefix + "PressureScatter", "true");
                Param(xml, prefix + "ScatterUseCurve", "false");
                Param(xml, prefix + "ScatterValue", XmlConvert.ToString(m.Scatter));
                Param(xml, prefix + "Scattering/AxisX", XmlConvert.ToString(m.BothAxes));
                Param(xml, prefix + "Scattering/AxisY", "true");
            }
            if (m.Flip || m.X || m.Y)
            {
                Param(xml, prefix + "PressureMirror", "true");
                Param(xml, prefix + "HorizontalMirrorEnabled", XmlConvert.ToString(m.Flip || m.X));
                Param(xml, prefix + "VerticalMirrorEnabled", XmlConvert.ToString(!m.Flip && m.Y));
                Param(xml, prefix + "MirrorValue", "1");
                Param(xml, prefix + "MirrorUseCurve", XmlConvert.ToString(m.Flip));
                Param(xml, prefix + "MirrorUseSameCurve", "false");
                if (m.Flip) Param(xml, prefix + "MirrorSensor", Sensor("fuzzy", 0, 1), true);
            }
        }

        private static void Resource(XmlWriter xml, string type, string file, string name, string id, byte[] bytes)
        {
            xml.WriteStartElement("resource");
            xml.WriteAttributeString("type", type);
            xml.WriteAttributeString("filename", file);
            xml.WriteAttributeString("name", name);
            xml.WriteAttributeString("md5sum", id);
            xml.WriteBase64(bytes, 0, bytes.Length);
            xml.WriteEndElement();
        }

        private static void Texture(XmlWriter xml, KritaPlan p, string id)
        {
            const string prefix = "Texture/Pattern/";
            Param(xml, prefix + "Enabled", "true");
            // Preserve the untextured dab at zero depth instead of erasing it.
            Param(xml, prefix + "UseSoftTexturing", "true");
            Param(xml, prefix + "PatternFileName", PaperName(id), true);
            Param(xml, prefix + "Name", PaperName(id), true);
            Param(xml, prefix + "PatternMD5Sum", id, true);
            Param(xml, prefix + "Scale", XmlConvert.ToString(p.PaperScale));
            Param(xml, prefix + "Invert", XmlConvert.ToString(p.PaperInvert));
            Param(xml, prefix + "TexturingMode", XmlConvert.ToString(p.PaperMode));
            Param(xml, prefix + "Strength", XmlConvert.ToString(p.PaperStrength));
            Param(xml, "PressureTexture/Strength/", "true");
            Param(xml, "Texture/Strength/StrengthVersion", "2");
            Param(xml, "Texture/Strength/UseCurve", "false");
            Param(xml, "Texture/Strength/Value", XmlConvert.ToString(p.PaperStrength));
        }

        private static byte[] Preset(KritaPlan p, string id, byte[] embedded,
            string secondId, byte[] extra, string paperId, byte[] paper)
        {
            if ((embedded == null ? 0 : embedded.Length) + (paper == null ? 0 : paper.Length) > 12 * 1024 * 1024) throw Limit();
            var text = new StringBuilder();
            using (var xml = XmlWriter.Create(text, new XmlWriterSettings { OmitXmlDeclaration = true }))
            {
                xml.WriteStartElement("Preset");
                xml.WriteAttributeString("name", p.Name);
                xml.WriteAttributeString("paintopid", "paintbrush");
                int count = (extra == null ? 0 : 1) + (embedded == null ? 0 : 1) + (paper == null ? 0 : 1);
                xml.WriteAttributeString("embedded_resources", XmlConvert.ToString(count));
                if (count != 0)
                {
                    xml.WriteStartElement("resources");
                    if (embedded != null) Resource(xml, "brushes", FileName(id), MaskName(p.Mask), id, embedded);
                    if (extra != null) Resource(xml, "brushes", FileName(secondId), MaskName(p.SecondTip), secondId, extra);
                    if (paper != null) Resource(xml, "patterns", PaperName(paperId), PaperName(paperId), paperId, paper);
                    xml.WriteEndElement();
                }
                Param(xml, "paintop", "paintbrush", true);
                Param(xml, "brush_definition", BrushDefinition(p.Mask, id, p.Angle, p.Spacing, p.Diameter, p.Ratio, p.Fade), true);
                Param(xml, "SizeValue", "1");
                Param(xml, "FlowValue", "1");
                Param(xml, "OpacityValue", "1");
                // Krita can apply pressure to opacity or flow even when Pressure* is false.
                Dynamics(xml, p);
                if (p.Second != null) Masking(xml, p, secondId);
                if (paperId != null) Texture(xml, p, paperId);
                xml.WriteEndElement();
            }
            if (Encoding.UTF8.GetByteCount(text.ToString()) > 16 * 1024 * 1024) throw Limit();
            using (var png = new MemoryStream())
            {
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(Preview(p)));
                encoder.Save(png);
                // Insert Krita's PNG text chunks immediately after IHDR. iTXt keeps UTF-8 names.
                using (var result = new MemoryStream())
                {
                    result.Write(png.GetBuffer(), 0, 33);
                    Chunk(result, "tEXtversion\0" + "5.0");
                    Chunk(result, "iTXtpreset\0\0\0\0\0" + text);
                    result.Write(png.GetBuffer(), 33, (int)png.Length - 33);
                    return result.ToArray();
                }
            }
        }

        private static BitmapSource Preview(KritaPlan p)
        {
            var image = p.Computed ? p.Brush.Simulate(180) : BrushImages.Render(p.Mask, 180, Colors.Black);
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, 200, 200));
                double scale = 180.0 / Math.Max(image.PixelWidth, image.PixelHeight);
                double w = image.PixelWidth * scale, h = image.PixelHeight * scale;
                dc.DrawImage(image, new Rect((200 - w) / 2, (200 - h) / 2, w, h));
            }
            var preview = new RenderTargetBitmap(200, 200, 96, 96, PixelFormats.Pbgra32);
            preview.Render(visual);
            return preview;
        }

        private static void Chunk(Stream output, string text)
        {
            var data = Encoding.UTF8.GetBytes(text);
            Number(output, (uint)data.Length - 4);
            output.Write(data, 0, data.Length);
            Number(output, ~StoredZip.UpdateCrc(UInt32.MaxValue, data, data.Length));
        }

        private static void Number(Stream output, uint number)
        {
            for (int i = 24; i >= 0; i -= 8) output.WriteByte((byte)(number >> i));
        }
    }
}
