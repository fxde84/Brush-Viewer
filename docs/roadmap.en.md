# FX Brush Viewer roadmap

**English** · [Deutsch](roadmap.de.md) · [User guide](../README.md)

First we close gaps in opening, managing and transferring brushes. Then we improve selection and comparison across large collections. The portable Windows app remains usable on its own.

**15 December 2026** · [Latest download](https://github.com/fxde84/Brush-Viewer/releases/latest) · [v0.14.0 notes](v0.14.0.md#english)

**Steps 3.1 through 3.2a** are implemented and have passed local tests. Three brushes were tried in Clip Studio Paint and ten previews were compared with Krita. Direct comparison in Photoshop and Procreate acceptance on iPad are pending. For **3.3a and 3.3a.1**, raster tips and computed shapes were tested locally in Krita on Windows. The numbers identify development steps. Releases are planned separately.

## Order and acceptance criteria

| Step | Status | Goal and verifiable outcome |
| --- | --- | --- |
| 1 · Procreate | [Implemented](https://github.com/fxde84/Brush-Viewer/pull/12), iPad test pending | Combine whole brushes from multiple sources into a native set. Windows tests confirmed order and original data. Complete the [iPad import and drawing check](procreate-format-check.md) separately. |
| 2 · Persistent library | [Implemented](https://github.com/fxde84/Brush-Viewer/pull/13) | Scan folders recursively and save favorites and tags. After restarting, find a brush by tag and open it directly. |
| 3.1 · Clip Studio Paint | [Implemented](https://github.com/fxde84/Brush-Viewer/pull/19) and [checked with Clip Studio Paint](sut-format-check.md) | Open real `.sut` files, associate previews and resources with their brush and export embedded original images. See the acceptance criteria below. |
| 3.2 · Krita | [Implemented](https://github.com/fxde84/Brush-Viewer/pull/21) and [compared with Krita 5.3.5](krita-format-check.md) | Read individual `.kpp` presets and brushes in `.bundle` archives. Distinguish previews, available tips, textures and missing references. Verify resource export as in 3.1. |
| 3.2a · Shared brush model and Photoshop | [Implemented and tested locally](abr-format-check.md) | Six ABR files yielded 217 presets and 105 masks. Two presets sharing a mask remain individually selectable and retain separate assignments. |
| 3.3 · Native output formats | In progress | Define which settings survive each conversion. Show differences before saving and verify the result in the target application. |
| 3.3a · Photoshop → Krita | [Released in v0.9.0](krita-export.en.md) | KPP and bundle output with a conversion report. Krita loaded and painted with 190 simplified presets. 27 computed main tips stayed blocked in v0.9.0. |
| 3.3a.1 · Computed tips | [Implemented and tested locally](krita-export.en.md) | All 27 previously blocked shapes can be saved as native Krita tips. Krita painted with all 217 presets. Direct comparison with Photoshop is pending. |
| Large ABR files | [Tested locally](abr-format-check.md) | Load masks on demand. Browse large collections, export individual tips at their original size and add them to packs. |
| 3.3a.2 · Dynamics | [Implemented and tested locally](krita-export.en.md) | Size and angle jitter, scatter and pressure with minimum values measured in Krita. Physical stylus and Photoshop comparison pending. |
| 3.3a.3 · Textures | [Implemented and tested locally](krita-export.en.md) | Resolved 118 pattern references. Verified preview, PNG export and texture effects in Krita. Direct Photoshop comparison pending. |
| 3.3a.4 · Dual brushes | [Implemented and tested locally](krita-export.en.md) | 142 masking brushes, including 84 with a texture. Seven modes tested, with a fallback for linear height. One high-scatter case produces mostly blank strokes. Photoshop comparison and physical pen test pending. |
| 3.3a.5 · Final verification | [Technical checks complete, hands-on checks pending](krita-export.en.md) | Automated dialog import and restart with 292 presets. Five tests per control brush across 75 presets in two runs. Manual import, physical pen and Photoshop comparison pending. |
| 3.3b · Krita → Photoshop | Planned | Investigate modern ABR output and reverse conversion after the extensions to 3.3a. |
| 4 · Windows Explorer | Planned | Provide a separate, optional preview extension for `.abr` and `.brushset`. The portable EXE continues to work without the extension. |
| 5 · Visual library | Planned | Add a cached thumbnail grid, history, combined filters and saved searches. Select results across files to tag, compare and add to a pack together. |
| 6 · Stroke comparison and pen tablets | Planned | Compare more than two tips along the same saved path. Replay pen pressure consistently and retain mouse controls. |
| 7 · Duplicates and similarity | Planned | Distinguish identical files, pixel-identical tips and similar results across the library. Explain matches and show differences. Never delete automatically. |
| 8 · Intelligent selection | Planned | Evaluate search by sample stroke, pack version comparison and other selection tools separately. Use known brushes to check which suggestions help people find brushes or assemble a set. |

## Import from Clip Studio Paint and Krita

Steps 3.1 and 3.2 share the same acceptance criteria.

- **Display.** Each brush remains visible with its name and source even when a tip is missing. Previews, embedded tips, textures and external references are clearly distinguishable. Brushes with multiple tips show which tips belong to them.
- **Library.** Multi-file import, drag and drop, search, gallery, favorites and tags work with the new formats. Moved sources stay linked when the match is unambiguous.
- **Export.** An original-size PNG matches the dimensions and decoded pixels of the embedded resource. A stroke preview never substitutes for the original tip. Suitable resources support zoom, batch export, stroke comparison, custom packs and OpenRaster.
- **Verification.** Format reports use real files to document available data. Tests also cover corrupt files, both languages, both themes and existing formats. Outstanding device tests remain visible.

## From brush presets to conversion

**3.2a** brings together the findings from both imports. The shared model distinguishes sources, presets, previews, image resources, references and settings. Two ABR presets sharing a mask retain their own names, readable settings and favorites. The existing tip view remains available. Users can resolve ambiguous matches themselves.

**3.3** adds native output formats. Before saving, FX shows which values such as spacing, pressure and grain each conversion preserves, approximates, omits or fails to recognize. The display distinguishes source values, fallbacks and simulated previews. The test report records whether import and drawing in the target application succeeded or are still pending.

## Ideas for later selection tools

Possible experiments for step 8 include selecting a small, varied set from a large collection, finding the most revealing comparison stroke, comparing at output size and restoring project-specific brushes. Each experiment will assess whether the proposed feature makes the task easier than the current workflow.
