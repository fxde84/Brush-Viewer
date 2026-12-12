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

## Findings for 3.2a

| Area | Finding |
| --- | --- |
| Source and preset | One `Node` per file. FX uses `NodeName` or the filename as a fallback. The catalog identifies a preset by `NodeUuid` within its source, falling back to the file SHA-256. `NodeVariantID` selects the active `VariantID`. The reset variant in `NodeInitVariantID` may reference different materials. |
| Preview | The collection contained `thumbnail/thumbnail.png` in the material archive. FX labels it as a material thumbnail. A readable PNG in `NodeCustomIcon` takes precedence and is labeled as a tool icon. The examples did not establish a separate stroke preview. |
| Tips | Active entries in `BrushPatternImageArray` supply order, names and paths. FX matches them to `MaterialFile.OriginalPath`. Missing or ambiguous matches remain visible. FX never opens external material paths. |
| Image data | `FileData` contains a TAR archive. The verified layout has one populated raster layer in a C2F file with 1024-byte pages, 256 × 256 tiles, 8-bit grayscale and alpha. Layer dimensions may differ from canvas dimensions. Other layer and channel layouts are excluded from export. |
| Textures | All 123 active presets had an empty `TextureImage`. Synthetic fixtures cover a separate reference, association and export of an embedded texture. Verification with a real texture remains open. |
| Settings | `BrushSize`, `BrushInterval`, `BrushUsePatternImage` and `BrushPatternOrderType` are readable raw values. Small Splatter reports size 250 and interval 165.5. `BrushSizeEffector` contains variable-length binary data. Pressure curves, units and brush behavior remain unverified. Stroke comparison uses FX preview settings. |

## Reproducing the check

The default `tests/Test-Sut.ps1` run uses two synthetic compressed SQLite files. Regenerating them with `tests/make-sut-fixtures.py` requires Python 3.11+ with SQLite serialization. The Windows tests themselves do not require Python. They also cover out-of-order materials, reset settings, missing references, a truncated layer, a damaged database and a preset without a tip.

For the optional comparison, store the [original collection](https://shooting-stars.org/csp/_all_CSP.zip) locally as `dist/examples.zip` under the publisher's [terms of use](https://shooting-stars.org/terms). After building, run the following command.

```powershell
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Sut.ps1 -SampleArchive .\dist\examples.zip
```

A separate Python check using SQLite, TAR, zlib and Pillow followed the active references, assembled tiles and cropped each buffer to the stored layer dimensions. Each SHA-256 covers width and height as two little-endian 32-bit integers followed by straight-alpha pixels. RGBA and BGRA are identical for these grayscale samples. The test verifies the archive version and compares the SHA-256 of concatenated image digests in archive and preset order. The original brushes stay outside the repository.

Windows verification covers the tested files. Newer SUT variants, color materials and comparison inside Clip Studio Paint are still open. Native SUT writing and translation of brush settings belong to a later step.
