# Krita import and pixel comparison

**English** · [Deutsch](krita-formatpruefung.md) · [User guide](../README.md)

**12 December 2026 · Step 3.2** – Local Windows tests produced 261 presets with previews and 370 original-size PNG exports. All dimensions and decoded pixels matched the independent reference. Ten previews were also compared with Krita 5.3.5.

## Files tested

Counts reflect each use of an image. GIH frames count individually. A shared tip counts once for each preset using it.

| File in the [Krita source tree](https://github.com/KDE/krita/tree/3e209ff68cdfbfda7826d52fdd0a02d711d628ce/) | Presets | Tips | Masking tips | Textures |
| --- | ---: | ---: | ---: | ---: |
| [1] `Krita_3_Default_Resources.bundle` | 131 | 120 | 0 | 8 |
| [1] `Krita_4_Default_Resources.bundle` | 117 | 192 | 2 | 21 |
| [1] `RGBA_brushes.bundle` | 6 | 14 | 1 | 4 |
| [2] `b)_Basic-5_Size_default.kpp` | 1 | 0 | 0 | 0 |
| [2] `j)_WaterC_Basic_Lines-Dry.kpp` | 1 | 0 | 0 | 1 |
| [2] `j)_WaterC_Basic_Lines-Wet-Pattern.kpp` | 1 | 0 | 0 | 1 |
| [3] `test-embedded-resources-2.2.kpp` | 1 | 0 | 0 | 1 |
| [3] `test-embedded-resources-5.0.kpp` | 1 | 1 | 0 | 1 |
| [3] `test-embedded-resources-bad-md5.kpp` | 1 | 1 | 0 | 1 |
| [4] `preset-stripes-vert-v2.kpp` | 1 | 0 | 0 | 1 |
| **Total** | **261** | **328** | **3** | **39** |

[1]: https://github.com/KDE/krita/tree/3e209ff68cdfbfda7826d52fdd0a02d711d628ce/krita/data/bundles
[2]: https://github.com/KDE/krita/tree/3e209ff68cdfbfda7826d52fdd0a02d711d628ce/krita/data/paintoppresets
[3]: https://github.com/KDE/krita/tree/3e209ff68cdfbfda7826d52fdd0a02d711d628ce/libs/image/tests/data
[4]: https://github.com/KDE/krita/tree/3e209ff68cdfbfda7826d52fdd0a02d711d628ce/libs/image/tests/data/conflicting-patterns

## Findings and limitations

- The KPP thumbnail stays on the card. Basic-5 has a generated tip. Both WaterC presets contain a texture and reference external tips. FX never opens external paths.
- The Krita 3 bundle omits `Special_dyna_dots.kpp` from the manifest. FX shows the available preset with a warning. In the Krita 4 bundle, `fairy-dust.gih` contains only one of four declared frames. FX reads the complete 128 × 128 image and flags the discrepancy. The SVG tip of Stamp Leaves has no raster original.
- Of nine active masking brushes in the bundles, three have stored raster tips and four have generated tips. The RGBA bundle lacks `rake_sparse.png` and `rock_pitted.gih`.
- The 2.2 sample stores a double Base64-encoded texture. For the bad MD5 sample FX skips the obsolete CDATA value of `PatternMD5`. Resource and manifest checks remain active.
- Tests compare 8-bit color values including transparency. FX excludes PNG originals above eight bits per channel from export. FX does not copy ICC profiles. Color-managed applications may display the result differently.

## Comparison with Krita 5.3.5 on Windows

The three standalone presets Basic-5 Size, WaterC Basic Lines-Dry and WaterC Basic Lines-Wet-Pattern and the Krita 4 and RGBA bundles came from the portable build. Each of these five files matched the corresponding test input above by SHA-256.

Krita’s `kritarunner` (build `1706bc8`) provided the names through `Krita.instance().resources("preset")` and the previews through `image()`. The three standalone presets, Stamp Sparkles and all six RGBA presets matched FX in dimensions (200 × 200 pixels) and SHA-256 of decoded BGRA pixels. Krita displays spaces in place of underscores for these names. FX shows the stored name.

Krita’s brush list includes `fairy-dust.gih` with a 128 × 128 preview as well as `rake_sparse.png` and `rock_pitted.gih`. Krita can access the latter two outside the RGBA bundle. When reading just that bundle, FX therefore flags the external masking tips for Rake and Impasto. This comparison covers resources and previews. Drawing and stroke equivalence remain untested.

## Resource mapping

FX reads the name from `Preset/@name` with a filename fallback, the engine from `paintopid` and the preview from the KPP image. Source and internal KPP path distinguish bundle presets. Individual KPP files use the file’s SHA-256 digest for identification. A shared tip alone cannot identify a preset.

`brush_definition`, enabled `Texture/Pattern/` fields and `MaskingBrush/Preset/` when masking is enabled determine resource roles. FX considers embedded images and manifest entries in the corresponding folder. Depending on the file, checksums, paths or unique filenames identify resources. Ambiguous matches remain unresolved. Missing or damaged KPP entries in the manifest retain a name derived from the path. FX does not transfer pressure curves or blending behavior to its stroke preview. [Conversion to Krita](krita-export.en.md) is covered separately.

## Repeating the test

Place the ten files from the linked directories at the specified commit directly in `dist/krita`. The repository does not include these originals.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Krita.ps1 -SampleFolder .\dist\krita
```

Without `-SampleFolder` the test uses only the bundled examples from [make-krita-fixtures.py](../tests/make-krita-fixtures.py). They cover damaged files, ambiguous paths, a KPP thumbnail disguised as a PNG and two presets sharing a tip with independent favorites and tags.

The independent reference used Python, Pillow and raw GBR, GIH and GPAT records. Each image digest is SHA-256 over width and height as two little-endian four-byte integers followed by straight BGRA bytes. A second SHA-256 digest combines the binary image digests for each source. Manifest order comes first, followed by additional KPP files in archive order. Each preset contributes its tips and texture, then its active mask images. [Test-Krita.ps1](../tests/Test-Krita.ps1) decodes the exported PNGs and compares the results with these references.

See the Krita manual for [brush presets](https://docs.krita.org/en/reference_manual/resource_management/paintoppresets.html) and [resource management](https://docs.krita.org/en/reference_manual/resource_management.html).
