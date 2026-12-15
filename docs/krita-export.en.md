# Photoshop → Krita on Windows

**English** · [Deutsch](krita-export.de.md) · [Guide](../README.md)

## What reaches Krita

For raster tips a single KPP embeds a GBR tip. A bundle can share one GBR tip across several presets. From v0.10.0, FX also supports computed round and elliptical tips using Krita’s `auto_brush`. The 200 × 200 thumbnail illustrates the main tip. Krita’s Pixel Brush Engine generates the shape from its parameters.

| Property | Result |
| --- | --- |
| Name | Underscores become spaces. Repeated names receive a numeric suffix. Bundle paths are independent of display names. |
| Main tip | Width, height and 8-bit opacity are preserved. For 16-bit input FX uses the mask converted on import and marks the result as approximate. |
| Computed tip | Roundness sets the axis ratio. Hardness controls fade on both axes. Confirm this approximation before exporting. |
| Spacing | Enabled values from 1 to 1,000% are divided by 100. Auto spacing stays off. Missing, disabled or unusable spacing gets an explicit 25% fallback. |
| Diameter and angle | For raster tips, the longer side determines the scale. Original size and 0° are the defaults for missing or invalid values. Angles are converted to radians. Visual correspondence with Photoshop remains unverified. |
| Pressure | Recognized pen pressure drives size and opacity using a linear approximation with readable minima. Custom curves, opacity jitter and flow dynamics are omitted. |
| Random variation per dab | FX approximates size and angle jitter and scatter across the path or along both axes. Scatter is capped at 500%. The count stays at one dab per step. |
| Other settings | Raster roundness and hardness are not transferred separately. Unrecognized fields are flagged. |
| Blocked presets | Missing and ambiguous main masks remain blocked. Computed tips require a diameter of 1 to 10,000 pixels, positive roundness, a valid angle and valid hardness. |

**Kept** refers to the individual readable setting. Partial conversions require confirmation. FX selects a bundle when the combined decoded masks and texture exceed just under 12 MiB. The collection has a 512 MiB memory limit. Masks count per use and shared bundle PNG patterns count once per resource. Reopen any source that has changed by the time FX checks it on save.

## 3.3a.5 · Comparison with v0.14.0

**Technical testing in Krita is complete.** Direct comparison with Photoshop, a fully manual import and physical pen input remain pending. The measurements show how the brushes behave in Krita. They cannot establish equivalence with Photoshop.

![Seven Krita brushes showing dabs, lines, curves, pressure ramps and repeated strokes](screenshots/krita-strokes-en.png)

The chart displays sections of measured alpha channels as black on white at the same scale. **FXMinSize** changes size and **FXMinOpacity** changes opacity. The only difference between **FXMltp** and **FXDualPaper** is the added paper texture.

### Import and restart

On 15 December 2026 on Windows, the [released executable](https://github.com/fxde84/Brush-Viewer/releases/tag/v0.14.0) exported a bundle of 217 presets from six collections. Another 81 synthetic cases produced one KPP and a bundle containing 74 presets. The six blocked cases had a missing primary mask or invalid shape parameters. FX reopened all three files without resource warnings.

An automated dialog test in Krita 5.3.5 used a fresh resource profile. It opened Manage Resources for the KPP and Manage Resource Libraries for the two bundles, using the Qt file chooser. The number of test presets increased from 0 to 1, then to 75 and finally to 292. After restart, all 292 could be selected and verified by filename.

**High scatter remains an edge case.** 216 of the 217 collection brushes deposited paint on the first attempt. One dual brush needed eight attempts to reach an alpha sum of 255 across the entire layer, equivalent to just one fully opaque pixel. Try exporting without the second tip if strokes are blank. The dual brush section below reports the earlier comparison with the mask off.

### Measurements

Each test started on its own transparent 768 × 512 px RGBA/U8 layer with a 64 px brush. A line from (256, 256) to (257, 256) represents a single dab. The straight line ends at (512, 256). The quadratic curve has the same endpoints as the straight line and a control point at (384, 96). Simulated pressure is 100% except for the ramp from 10 to 100%. The repeated stroke draws two lines on the same layer. Alpha sum adds all opacity values from 0 to 255. Coverage counts pixels with nonzero opacity.

| Property | Result |
| --- | --- |
| Shape | The principal axes of FXTurn and FXBack measured +30.03° and −30.03°. Both axis ratios measured 0.494 against a target of 0.50. The calculation weights pixel positions by opacity. |
| Size | FXMinSize covered 3,846 pixels on the straight line and 3,254 on the pressure ramp. |
| Opacity | FXMinOpacity covered 3,846 pixels in both cases. Alpha sum fell from 918,852 to 558,490. FXOff stayed at 918,852. |
| Distribution | FXSpace50 placed eight dabs along the line. Random controls vary position, shape or orientation. The single dab for FXClamp from dual.abr was blank on the second run. |
| Texture | FXPaper repeated its stripes every 16 px. A second pass increased the line’s alpha sum from 1,426,350 to 1,782,330. |
| Combination | Adding a texture to the dual brush reduced the curve’s alpha sum from 3,573,931 to 2,735,056. |

All 75 controls went through the five tests twice, with a restart between runs. For 61 presets without random controls, all 305 alpha channels matched by SHA-256. For 14 randomized presets, 69 of 70 measurements differed. Distributions across multiple strokes are more informative for these brushes than individual checksums.

### Repeat the tests

1. After building, run `powershell.exe -STA -NoProfile -ExecutionPolicy Bypass -File tests/Export-KritaChecks.ps1` from the project directory. To use the released version, add `-Executable` with its path. The [export script](../tests/Export-KritaChecks.ps1) writes both synthetic files to `dist/krita-checks`. For another export, choose a new folder with `-Destination`.
2. In a clean Krita test profile, import `fxSingle.kpp` through **Manage Resources** and `Controls.bundle` through **Manage Resource Libraries**. Restart Krita. All 75 control presets should be available. In particular, check the texture of FXDualPaper from the individual file.
3. Open and run [krita-strokes.py](../tests/krita-strokes.py) in Krita’s Scripter. The script selects the test brushes in sequence and prints the temporary folder containing `results.csv`. The CSV contains 375 rows of measurements and checksums. Restart and repeat. These controls do not require the 217 collection presets.
4. For the pending physical pen test, draw three slow strokes each with FXMinSize and FXMinOpacity, increasing pressure from light to firm. Record the device, driver and pressure curve. For the Photoshop comparison, use the same source presets and paths, save transparent original strokes and assess shape, opacity, distribution and texture separately.

## Dual brushes · local verification on 15 December 2026

**Use second tip as a mask** applies to the current preset. The preview still shows the main tip. FX writes both tips to the KPP or bundle. The second tip scales with the first and retains separate angle and spacing settings. Computed masks use roundness and approximate hardness. For unresolved tips, invalid shapes or unknown modes, FX offers the main tip with a warning. A readable texture remains active even without the mask.

Krita’s [masked brush](https://docs.krita.org/en/reference_manual/brushes/brush_settings/masked_brush.html) uses Wash mode. Paint buildup and opacity can differ. FX limits secondary scatter to 500% and transfers the axis selection. Random flipping is approximated horizontally. For multiple dabs FX divides spacing by the mean count with a 1% spacing floor. Count jitter therefore affects average density. Individual dab groups and additional controls are omitted. High scatter can prevent the tips from overlapping. Try longer strokes or turn off the mask.

Six ABR files supplied 142 active dual brushes with 126 raster masks and 16 computed masks. 84 also use a texture. Column n counts presets per mode. α is the sum of 8-bit alpha values for each control dab in [dual.abr](../tests/dual.abr). Krita 5.3.5 on Windows drew on a blank RGBA/U8 layer at 64 px and full simulated pressure from (512, 512) to (513, 512).

| ABR | Krita | n | α |
| --- | --- | ---: | ---: |
| `Mltp` | `multiply` | 2 | 209554 |
| `Drkn` | `darken` | 8 | 247566 |
| `Ovrl` | `overlay` | 6 | 418170 |
| `CBrn` | `burn` | 29 | 288392 |
| `linearBurn` | `linear_burn` | 5 | 172126 |
| `hardMix` | `hard_mix_photoshop` | 88 | 423300 |
| `linearHeight` | `hard_mix_softer_photoshop` * | 4 | 439020 |

\* Krita 5.3.5 supports linear height only for textures. FX uses a clamped linear ramp as a labeled fallback for the mask. This leaves the texture available for the paper pattern.

- The baseline α was 467816, compared with 279830 for texture alone, 209554 for the multiply mask alone and 119926 for both.
- At 10, 25, 50, 75 and 100% pressure, α remained constant without pressure control. With opacity pressure enabled, α increased from 21098 to 209554. The second tip had no additional pressure curve.
- Sets of 32 dabs showed both mirror orientations and variation in scatter. On a 256 px stroke, α increased from 2948304 to 3223388 with three dabs per interval instead of one.
- 36 deterministic samples matched pixel for pixel between KPP, bundle and bundle after restart. FX reopened all 217 presets without resource warnings. Drawing tests used isolated resource folders. Menu import, a physical pen and comparison with Photoshop remain pending.

**High-scatter limitation.** At 64 px with a 256 px stroke, 216 of 217 presets deposited paint within 32 attempts. After restart the remaining preset produced an alpha sum of only 255 on attempt 20. In a separate check of that dual brush (hard mix, small secondary tip, scatter on both tips), 62 of 64 strokes were blank. All 64 strokes painted with the mask off. Export without the mask for this combination.

## Textures · local verification on 15 December 2026

FX matches pattern IDs within each ABR file. Names are display labels. In **Brush presets**, click the texture to inspect it. **PNG** saves the original tile with transparency. The preset's scale, inversion and depth apply when painting. The simulated main tip and FX stroke preview do not show the paper effect.

FX supports 8-bit grayscale and RGB with optional transparency, uncompressed or PackBits encoded. Each pattern is limited to 16,384 pixels per side and 16,777,216 pixels overall. The same limits apply to the scaled tile. FX reports a fallback to 100% scale if the result exceeds them. Missing, damaged, ambiguous or unsupported patterns cannot be saved as PNG. FX reports the omitted texture before exporting a simplified preset.

Scale, inversion and constant depth are approximate. FX uses Krita's Multiply, Subtract, Darken, Color Dodge, Color Burn, Hard Mix, Height and Linear Height modes. FX reports Multiply as the fallback for unknown modes. Dynamic depth control and other Photoshop options may differ. Both KPP and bundle exports include the PNG pattern. Multiple presets in a bundle can share one resource.

| Check | Result |
| --- | --- |
| Six ABR files | All 118 active references resolved, including 100 on sampled tips and 18 on computed tips. 30 distinct IDs across 31 records. |
| Original images | An independent Python reader compared all 31 patterns with the exported PNGs. Dimensions and every color and alpha value matched. |
| Combined bundle | FX opened 217 presets and all 118 texture references without warnings. All 118 textures retained identical pixels on import. 62 presets required a bundle. Krita 5.3.5 on Windows painted a visible line with every preset. |
| Controls | All 14 presets from `tests/paper.abr` produced identical alpha pixels as standalone KPPs, in the bundle and after restart. Separate resource folders contained no preinstalled test patterns. |

For the control measurement, paint at 64 px and full simulated pressure on a blank RGBA/U8 layer from (512, 512) to (513, 512). On the center row from x = 488 to 535, alpha stayed at 255 with the texture off and at 0% depth. At 25% depth, values ranged from 199 to 247. At 100%, they ranged from 32 to 224. Doubling scale increased stripe spacing from 16 to 32 px. Inversion swapped light and dark areas. These measurements verify the effect in Krita. Direct comparison with Photoshop is pending.

## Dynamics · local verification on 14 December 2026

Krita 5.3.5 on Windows painted with all 217 presets from one bundle (190 sampled and 27 computed tips). At 64 px and full simulated pressure, every line from (512, 512) to (768, 512) produced visible alpha. Size jitter and angle jitter were each active in 183 presets. Scatter was above zero in 140. FX detected pressure control for size in 189 presets and opacity in 22.

For isolated measurements, export `tests/motion.abr` as a bundle. In Krita, use `paintLine` from (128, 128) to (129, 128) at 64 px on a fresh transparent layer (256 × 256, RGBA/U8). Measure 32 strokes at full pressure per random setting. The table shows population standard deviations across those strokes. Diameter is four times the square root of the largest eigenvalue of the alpha-weighted coordinate covariance matrix. Angle follows the major axis of the ellipse.

| Measurement | Off | Low | High |
| --- | ---: | ---: | ---: |
| Diameter (20 / 75%) | 0 px | 3.74 px | 13.14 px |
| Angle (5 / 35%) | 0° | 5.17° | 35.32° |
| Centroid Y (15 / 90%) | 0 px | 3.75 px | 18.61 px |

At 10, 25, 50, 75 and 100% pressure, diameter with a 40% minimum increased to 27.93 / 33.68 / 43.26 / 52.83 / 62.42 px. Separately, peak alpha with a 30% minimum rose to 94 / 121 / 166 / 210 / 255. With effects disabled, diameter and alpha stayed constant. The ordering of the random settings held after restart.

For combined size control, Krita multiplies two factors. Given minimum `m` and size jitter `j` (both 0 to 1), FX uses a random factor from `r = 1 − j × (1 − √m)` to 1. The pressure factor rises linearly from `m / r` to 1, starting at 0 for a zero minimum. This is an approximation. For `FXCombined`, mean diameter increased across all five pressure levels in the bundle before and after restart and in the standalone KPP (32 strokes per level each). Position and angle continued to vary.

High scatter can put dabs outside the canvas. The 950% case verifies the 500% cap in the file. A physical stylus, manual import and direct comparison with Photoshop remain untested.

## Computed tips · local verification on 13 December 2026

Version 0.10.0 adds 27 computed shapes to the 190 previously exportable presets. For all 27, the KPP diameter, roundness, angle, spacing and fade values derived from hardness matched the settings read from the source. A separate bundle of the original 190 presets remained byte-identical to the verified v0.9.0 output.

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
