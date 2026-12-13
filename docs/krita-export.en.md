# Photoshop → Krita on Windows

**English** · [Deutsch](krita-export.de.md) · [Guide](../README.md)

## What reaches Krita

For raster tips a single KPP embeds a GBR tip. A bundle can share one GBR tip across several presets. The development build also supports computed round and elliptical tips using Krita’s `auto_brush`. The 200 × 200 thumbnail illustrates the main tip. Krita’s Pixel Brush Engine generates the shape from its parameters.

| Property | Result |
| --- | --- |
| Name | Underscores become spaces. Repeated names receive a numeric suffix. Bundle paths are independent of display names. |
| Main tip | Width, height and 8-bit opacity are preserved. For 16-bit input FX uses the mask converted on import and marks the result as approximate. |
| Computed tip | Roundness sets the axis ratio. Hardness controls fade on both axes. Confirm this approximation before exporting. |
| Spacing | Enabled values from 1 to 1,000% are divided by 100. Auto spacing stays off. Missing, disabled or unusable spacing gets an explicit 25% fallback. |
| Diameter and angle | For raster tips, the longer side determines the scale. Original size and 0° are the defaults for missing or invalid values. Angles are converted to radians. Visual correspondence with Photoshop remains unverified. |
| Pressure | Recognized size and opacity pressure controls use a linear approximation. Custom pressure curves, transfer details and jitter are omitted. |
| Other settings | Secondary tips, textures, scattering and the roundness and hardness of raster tips are not transferred separately. Dual brushes paint with the primary tip alone. Unrecognized fields are flagged. |
| Blocked presets | Missing and ambiguous image masks remain blocked. Computed tips require a diameter of 1 to 10,000 pixels, positive roundness, a valid angle and valid hardness. |

**Kept** refers to the individual readable setting. Partial conversions require confirmation. The size limit for embedded masks is just under 12 MiB. Use a bundle for larger masks. The collection has a 512 MiB memory limit including repeated uses on import. Reopen any source that has changed by the time FX checks it on save.

## Computed tips · local verification on 13 December 2026

The development build adds 27 computed shapes to the 190 previously exportable presets. For all 27, the KPP diameter, roundness, angle, spacing and fade values derived from hardness matched the settings read from the source. A separate bundle of the original 190 presets remained byte-identical to the verified v0.9.0 output.

Krita 5.3.5 on Windows loaded all 217 presets from one bundle and the 27 new shapes as individual KPP files in a separate resource folder. Krita reported the expected diameters for the 27 shapes. After switching to 64 pixels, every preset produced visible opacity on its own blank layer. For each of the 27 shapes the alpha checksums for both the dab and the line matched between the single file and the bundle. Repeating the test after restart produced identical results.

**Control shapes.** [computed.abr](../tests/computed.abr) contains seven valid and five blocked examples. The [test suite](../tests/Test-KritaExport.ps1) also checks missing image references, invalid shape settings, mixed bundles and renewed confirmation when the selection changes.

1. Save all seven available shapes in a bundle and FXTurn as a single file. Use separate resource folders as described below.
2. In Krita at 64 pixels and full pressure, draw from (64, 64) to (65, 64) and on a second layer to (576, 64). Use a transparent 640 × 128 RGBA/U8 document. Read the alpha values after painting.
3. The measured axis ratio for FXFlat was about 0.49 for a requested 0.50. The principal axes of FXTurn and FXBack measured +30° and −30°. Pixel coordinates were weighted by opacity to estimate the axes. At (88, 64), the three round tips with 0, 40 and 100% hardness produced alpha values of 112, 131 and 255 out of 255.

These measurements show how Krita responds to the shape settings. Direct comparison with Photoshop, manual menu import and physical stylus input remain unverified.

![Computed elliptical tip with approximate fade](screenshots/krita-form-en.png)

## v0.9.0 baseline · verification on 13 December 2026

The six [ABR sample libraries](abr-format-check.md) contained 217 presets. 190 supported partial transfer. 27 had computed primary tips, three in A and 24 in E. An independent Python reader compared the ABR descriptors and decoded masks with the bundle data for all 190 outputs. Dimensions, 8-bit opacity and spacing matched. ZIP checksums, manifest and resource references were checked.

Krita 5.3.5 for Windows (build `1706bc8`) loaded all 190 presets and 88 distinct tips from a combined bundle. Diameters read through Krita’s API matched the output settings. Each preset was then set to 64 pixels for the stroke test. All produced visible opacity on separate empty layers.

### Repeatable drawing test

1. After building, run [Test-KritaExport.ps1](../tests/Test-KritaExport.ps1). The [fixture](../tests/conversion.abr) can be reproduced with [this script](../tests/make-abr-fixtures.py).
2. Save `FXSpace50` as a single KPP and all nine available presets as a bundle. The tenth entry stays blocked. Use separate fresh Krita resource folders. Place the KPP in `paintoppresets` or the bundle in the root and start Krita. This checks loading without an existing copy of the test tip.
3. For each preset, create a transparent layer in a 640 × 128 RGBA/U8 document and use Krita’s Python API to run `node.paintLine(QPoint(64,64), QPoint(576,64), 0.25, 1.0)`. After `doc.waitForDone()`, compare the alpha bytes from `node.pixelData(0,0,640,128)`. Restart Krita and repeat.

All ten strokes produced the same alpha digests after restart. Both the KPP and bundle versions of `FXSpace50` produced SHA-256 `6557e755e4f0ac19ab00cf416b6fcdfd740a1b937983847631ff2f260063be5a`. For a 64-pixel tip, 1% produced a continuous stroke, 50% a 32-pixel interval and 60% roughly 38 pixels. FXSize grew with pressure. FXOpacity became more opaque. With opacity control disabled, peak opacity stayed at 255 even at low pressure. The simplified dual brush produced the same stroke as the main tip alone.

The test supplied pressure through the API. A physical stylus, the manual import dialog and a direct stroke comparison with Photoshop remain untested. The original private collections are excluded from this repository.

[Krita brush presets](https://docs.krita.org/en/reference_manual/resource_management/paintoppresets.html) · [Krita resource management](https://docs.krita.org/en/reference_manual/resource_management.html)
