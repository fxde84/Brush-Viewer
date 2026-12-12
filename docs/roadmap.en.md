# FX Brush Viewer roadmap

**English** · [Deutsch](roadmap.de.md) · [Project rules](project-rules.en.md) · [User guide](../README.md)

First we close gaps in opening, managing and transferring brushes. Then we improve selection and comparison across large collections. The portable Windows app remains usable on its own.

**12 December 2026 · [v0.7.0](https://github.com/fxde84/Brush-Viewer/releases/tag/v0.7.0).** Next up is **3.1 · Clip Studio Paint**. The numbers identify development steps. Releases are planned separately.

## Order and acceptance criteria

| Step | Status | Goal and verifiable outcome |
| --- | --- | --- |
| 1 · Procreate | [Implemented](https://github.com/fxde84/Brush-Viewer/pull/12), iPad test pending | Combine whole brushes from multiple sources into a native set. Windows tests confirmed order and original data. Complete the [iPad import and drawing check](procreate-format-check.md) separately. |
| 2 · Persistent library | [Implemented](https://github.com/fxde84/Brush-Viewer/pull/13) | Scan folders recursively and save favorites and tags. After restarting, find a brush by tag and open it directly. |
| 3.1 · Clip Studio Paint | Next | Open real `.sut` files, associate previews and resources with their brush and export embedded original images. See the acceptance criteria below. |
| 3.2 · Krita | Planned | Read individual `.kpp` presets and brushes in `.bundle` archives. Distinguish previews, available tips, textures and missing references. Verify resource export as in 3.1. |
| 3.2a · Shared brush model and Photoshop | Planned | Apply findings from both imports and extend the ABR reader. Two presets sharing a mask remain individually selectable and retain separate assignments. |
| 3.3 · Native output formats | Planned | Define which settings survive each conversion. Show differences before saving and verify the result in the target application. |
| 4 · Windows Explorer | Planned | Provide a separate, optional preview extension for `.abr` and `.brushset`. The portable EXE continues to work without the extension. |
| 5 · Visual library | Planned | Add a cached thumbnail grid, history, combined filters and saved searches. Select results across files to tag, compare and add to a pack together. |
| 6 · Stroke comparison and pen tablets | Planned | Compare more than two tips along the same saved path. Replay pen pressure consistently and retain mouse controls. |
| 7 · Duplicates and similarity | Planned | Distinguish identical files, pixel-identical tips and similar results across the library. Explain matches and show differences. Never delete automatically. |
| 8 · Intelligent selection | Planned | Evaluate search by sample stroke, pack version comparison and other selection tools separately. Use known brushes to check which suggestions help people find brushes or assemble a set. |

## For 3.1 and 3.2

1. Inspect real files and document which fields can be read reliably. Keep private originals out of the public repository. Use reproducible fixtures in automated tests.
2. Show each brush with its name and source even when a tip is missing. Distinguish original previews, embedded tips, textures, multiple tips and external references. Never export a stroke preview as an original tip.
3. Check multi-file import, drag and drop, search, gallery and library, including favorites, tags and moved sources. Test zoom, original-size PNGs, batch export, custom packs, stroke comparison and OpenRaster with suitable resources.
4. Compare the dimensions and decoded pixels of exported original images against their sources. Test incomplete and corrupt files, both languages, both themes and existing formats. Record outstanding device tests separately.
5. Reuse shared structures where they already fit. Document differences for 3.2a. A full rewrite, new native output formats and reproducing painting behavior are outside the import acceptance criteria.

## Before native conversion

**3.2a** separates sources, presets, previews, image resources, references and settings. Shared masks can be stored once. Use an ABR file with two presets and one mask to verify that names, readable settings and favorites remain separate. Keep the existing tip view. Migrate old assignments only when matches are unambiguous.

**3.3** reports which settings such as spacing, pressure and grain were preserved, approximated, omitted or unrecognized for each supported conversion. Distinguish source values, fallbacks and simulated previews. Verify import and drawing in the target application. Record any missing check as pending.

## Ideas for later selection tools

Possible experiments for step 8 include selecting a small, varied set from a large collection, finding the most revealing comparison stroke, comparing at output size and restoring project-specific brushes. Define a concrete task for each experiment and compare it with the existing workflow.
