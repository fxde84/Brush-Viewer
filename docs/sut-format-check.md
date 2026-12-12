# Clip Studio Paint format check for 3.1

**English** · [Deutsch](sut-formatpruefung.md) · [User guide](../README.md) · [Roadmap](roadmap.en.md)

## Local Windows verification

123 individual SUT files from the [Shooting Stars collection](https://shooting-stars.org/cspbrush) produced 123 cards with material thumbnails and 204 exportable original images. 24 brushes had multiple tips, up to seven each. All 204 PNGs matched the independently decoded width, height and pixel data in active preset order.

| Brush | Exported tip dimensions in pixels |
| --- | --- |
| Droplets | 356 × 443, 566 × 523, 830 × 441, 444 × 206 |
| Small Ribbon Repeat 4 | 295 × 166 |
| Small Splatter | 286 × 354, 391 × 384, 412 × 396 |
| Spatter Spray | 1518 × 553 |

Spatter Spray has a 300 × 109 material thumbnail and a separate 1000 × 365 canvas preview. FX exports only the stored raster tiles of the material layer.

## Comparison with Clip Studio Paint EX 5.2.1

On Windows, [SAH_BrushSmear.sut](https://github.com/MCMaricopaAZ/Brushes/blob/3d206ece05e1efc12a048f9759f1abca1841abb5/SAH_BrushSmear.sut) and [sample.sut](https://github.com/tohsakarat/Brush-Converter/blob/bbf495805566adb938df33e2033d7ed060974689/sample.sut) were imported into a separate group. Tool details confirmed both tip and texture pairs for Sample and the separate texture for Smear. The **Perlenkette** color brush was exported from Clip Studio Paint as a SUT file. All three brushes drew strokes on a new canvas.

| File | Originals checked in FX, in pixels |
| --- | --- |
| Smear.sut | `flat-vertical 03` tip 268 × 660 and `Marble` texture 1000 × 1000 |
| Sample.sut | `*Soft*` tip 628 × 628 and `Fine textured02` texture 500 × 500. Secondary brush with `*Soft* A` 584 × 571 and `Drawing paper` 1000 × 1000 |
| Perlenkette.sut | Three color tips with transparency, 1617 × 852, 1021 × 852 and 892 × 852 |

All nine PNGs matched the independently decoded materials in width, height and every RGBA value. For Sample and Perlenkette the embedded layers were also byte-identical to the installed materials identified by the active references. The combined checks cover **126 SUT files and 213 PNGs**. Pixel equality applies to the original images. The drawing test confirms the brushes work in Clip Studio Paint. It did not assess stroke equivalence in FX.

On import, the German interface used the filenames Smear and Sample. FX displays the stored names `SAH_BrushSmear` and `测试 2` alongside the source file.

## Findings for 3.2a

| Area | Finding |
| --- | --- |
| Source and preset | One `Node` per file. FX uses `NodeName` or the filename as a fallback. The catalog identifies a preset by `NodeUuid` within its source, falling back to the file SHA-256. `NodeVariantID` selects the active `VariantID`. The reset variant in `NodeInitVariantID` may reference different materials. |
| Preview | The collection contained `thumbnail/thumbnail.png` in the material archive. FX labels it as a material thumbnail. A readable PNG in `NodeCustomIcon` takes precedence and is labeled as a tool icon. The examples did not establish a separate stroke preview. |
| Tips | Active entries in `BrushPatternImageArray` supply order, names and paths. FX matches them to `MaterialFile.OriginalPath`. Missing or ambiguous matches remain visible. FX never opens external material paths. |
| Image data | `FileData` contains a TAR archive. The verified layout has one populated raster layer in a C2F file with 1024-byte pages, 256 × 256 tiles and 8-bit channels. Tiles contain an alpha mask, optionally followed by grayscale or BGRX color data. FX takes opacity from the separate alpha mask. Layer dimensions may differ from canvas dimensions. Other layer and channel layouts are excluded from export. |
| Textures | The first 123 presets had an empty `TextureImage`. Smear and Sample contain separate textures. When `UseDualBrush` is active, `DualPatternImageArray` and `DualTextureImage` belong to the secondary brush. |
| Missing paths | In Sample every material row lacks `OriginalPath`, `CatalogPath` and `MaterialUuid`. For such files FX matches active `.:Install:` references against the role in `icedata/layerData.xml` and the layer name in the archive (`material.layer` or `material_0.layer`). FX labels these matches and requires a complete one-to-one mapping independent of row order. |
| Settings | `BrushSize`, `BrushInterval`, `BrushUsePatternImage` and `BrushPatternOrderType` are readable raw values. Small Splatter reports size 250 and interval 165.5. `BrushSizeEffector` contains variable-length binary data. Pressure curves, units and brush behavior remain unverified. Stroke comparison uses FX preview settings. |

## Reproducing the check

The default `tests/Test-Sut.ps1` run uses five synthetic compressed SQLite files. Regenerating them with `tests/make-sut-fixtures.py` requires Python 3.11+ with SQLite serialization. The Windows tests themselves do not require Python. They also cover out-of-order materials, reset settings, missing references, a truncated layer, a damaged database and a preset without a tip.

For the optional comparison, store the [original collection](https://shooting-stars.org/csp/_all_CSP.zip) locally as `dist/examples.zip` under the publisher's [terms of use](https://shooting-stars.org/terms). After building, run the following command.

```powershell
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Sut.ps1 -SampleArchive .\dist\examples.zip
```

A separate Python check using SQLite, TAR, zlib and Pillow followed the active references, assembled tiles and cropped each buffer to the stored layer dimensions. Each SHA-256 covers width and height as two little-endian 32-bit integers followed by straight-alpha pixels. RGBA and BGRA are identical for these grayscale samples. The test verifies the archive version and compares the SHA-256 of concatenated image digests in archive and preset order. The original brushes stay outside the repository.

For the nine additional images, store the three SUT files locally using the filenames above. In the German interface, select **Dekoration → Kleidung → Perlenkette** and choose **Tool(s) exportieren**. Append `-MaterialFolder .\dist\SUT-Pruefung-3-1` to the command or specify your own folder. The test checks the three cards, search and per-file SHA-256 digests in BGRA order, including colors under transparent pixels.

Verification covers the layouts described here. Native SUT writing and translation of brush settings belong to a later step.
