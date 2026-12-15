# FX Brush Viewer

**English** · [Deutsch](README.de.md)

Open brushes from Photoshop, Clip Studio Paint, Krita, Procreate and GIMP on Windows. Inspect presets, find favorites by tag and export embedded tips and textures. Convert supported Photoshop presets to individual Krita brushes or bundles. You can also import PNGs and combine tips from several files into a brush pack.

## Download

[What’s new in v0.13.0 and how to upgrade](docs/v0.13.0.md#english)

**[Download FX Brush Viewer for Windows](https://github.com/fxde84/Brush-Viewer/releases/latest/download/FX-Brush-Viewer.exe)** · [All releases](https://github.com/fxde84/Brush-Viewer/releases)

The portable app runs on Windows 10 and 11 with .NET Framework 4.8. Double-click `FX-Brush-Viewer.exe` to start. For the English interface, click the language button at the top and choose **English**. The app remembers your choice.

To try it, drop a brush file into the window, select a tip and choose **PNG** under **Export**. To collect tips from several files, choose **Add to pack**.

In v0.5.1 and v0.6.0, **Open download** in the startup notice opens the page for that release. **Later** hides the notice until the next start.

### Version and updates from v0.7.0

**Upgrading to v0.13.0.** From v0.7.0 you can install the update in the app once it is available on GitHub. For earlier versions, close the app, back up your EXE and replace it with the [latest Windows download](https://github.com/fxde84/Brush-Viewer/releases/latest/download/FX-Brush-Viewer.exe). Check the version on the [releases page](https://github.com/fxde84/Brush-Viewer/releases) before switching.

The **About** button at the bottom right shows the running version. Click it to open **About FX Brush Viewer** and see the latest stable release, version history, GitHub links and MIT license. The history and license work offline. **Check for updates** repeats the GitHub request and reports connection failures.

1. Open **About** or choose **View update** in the startup notice. Save changes to **My Pack** before updating.
2. Choose **Download and install** and confirm the restart. This closes the gallery and your current selection. You can close the dialog to cancel while the download is in progress.
3. The app checks the SHA-256 digest from GitHub, product name and version. It keeps the old EXE as a `.bak` file in the same folder and starts the new one under the original filename. If Windows refuses to launch it, the app attempts to restore the backup.

The folder must be writable. If there is no verifiable EXE or replacement fails, use **All releases** to download manually.

![About FX Brush Viewer with the running version, update check and version history](docs/screenshots/ueber.png)

*Example with a simulated update response for v0.13.0. The latest stable version depends on the most recent GitHub release.*

<a id="atelier-oberfläche"></a>

## Atelier interface

Both gallery views show the same nine brush tips in FX Brush Viewer v0.13.0. The light theme example uses German names and the dark theme example uses English names.

<a id="hell"></a>

### Light

![Light theme with the brush gallery on the left and the selected tip and export options on the right](docs/screenshots/atelier-hell.png)

<a id="dunkel"></a>

### Dark

![Dark theme showing the same gallery, tip preview and export options](docs/screenshots/atelier-dunkel-en.png)

## Folders, favorites and tags

![My library filtered by the Atelier tag, with a brush preview, favorites and saved tags](docs/screenshots/bibliothek.png)

1. Open **My library** from the start screen or the bottom right of the gallery. Choose **Add folder**. FX searches that folder and its subfolders for ABR, GBR, GIH, PNG, BRUSH, BRUSHSET, SUT, KPP and BUNDLE files. Each Procreate brush and each readable preset from modern Photoshop files, Clip Studio Paint and Krita has a separate entry.
2. Select a brush, check **Mark as favorite**, enter comma-separated tags such as `watercolor, wash` and click **Save changes**.
3. After restarting FX, open **My library** and search for `wash`. Select **Favorites only** to narrow the results. Double-click a result or choose **Open brush** to select it in the gallery or preset view. The library opens PNGs in their original colors with all borders intact.

FX stores folders, the brush index, favorites and tags locally in `%LOCALAPPDATA%\FX Brush Viewer\library.json`. **Clear library** closes the files in the current session. Your saved favorites and tags remain available in **My library**.

Opening the library checks for new, modified and missing files. **Refresh** also verifies file contents. If you move a file, add the new folder if needed. FX restores assignments when the file contents identify a unique move. Missing sources and brushes that cannot be matched reliably keep their previous assignments with a status message. Confirming **Remove folder** removes library entries that belong exclusively to that folder.

<a id="pinsel-öffnen-und-exportieren"></a>

## Open and export brushes

![Start screen with all nine file types and a button for My library](docs/screenshots/dropzone.png)

1. Drop one or more files into the window, or use Ctrl or Shift in **Open brushes** to select several. The viewer accepts `.abr`, `.gbr`, `.gih`, `.png`, `.brush`, `.brushset`, `.sut`, `.kpp` and `.bundle`. Each import adds to the gallery. Use **All sources** to filter by file.
2. Select a tip to preview it. Choose **Stroke** to see a sequence of stamps, or double-click the tile to zoom in.
3. Under **Export**, choose a format and what to save. You can export the current tip, marked tips, search results or the entire collection.
4. Under **Resolution**, choose a preset or enter the longest edge in pixels. The viewer preserves proportions and accounts for transparency at the edges when resizing. Leave the field empty to export at the original size.

**Compare two brush tips.** Mark two tips, including tips from different files, and click **Compare strokes** next to **Add to pack**. The two previews share the same tip size (longest edge in pixels), spacing (percentage of that size) and stroke opacity. Drag in either preview and release to try your own path, or click **Sample stroke** to restore the example. **Original size** and **Target size** open the corresponding tip in the zoomable detail view. The comparison settings apply only to the previews.

![Stroke comparison with two tips on the same curve and shared size, spacing and opacity controls](docs/screenshots/strichvergleich.png)

**PNG import.** Keep the image’s color and transparency, use its alpha channel as an opacity mask, or create a mask from the darker areas. The preview shows the selected mode. You can also trim empty borders.

### Open Photoshop presets (v0.8.0 and later)

**Large ABR files.** FX checks the masks when you open the file and loads images as you browse. The decoded masks can exceed 512 MiB in total. The combined limit across open files is 20,000 tips and presets. Press **Esc** to cancel import. Keep the file in place. If it changes, clear the selection and reopen it. Tips already added to your pack remain available. Pack and Krita output limits still apply.

![Two washes sharing a mask and the settings for the selected preset](docs/screenshots/pinselvorgaben-en.png)

1. Open a modern ABR file. **Brush presets** lists presets in file order. Select a card to inspect tips, textures and available settings such as spacing and angle. Hover over a value to see its source field.
2. **Tip gallery** shows each stored mask once. You can export the original dimensions as PNG. Computed round tips have a labeled simulation on the card. They have no stored image mask for PNG export.
3. Use **My library** to favorite and tag each preset independently. When you first upgrade from v0.7.0, FX saves a backup next to `library.json` as `library.json.pre-abr.bak`. For ambiguous matches select the **Previous assignment unresolved** row, check the preview under **Choose target preset** and click **Merge assignments**. Existing tags and favorites on the target are preserved.

**Textures from v0.13.0.** Click the pattern next to the selected preset to zoom in. Choose **PNG** to save the unmodified tile. [Krita export](docs/krita-export.en.md) includes the pattern and approximates scale, depth, inversion and blend mode. FX selects a bundle for large patterns. Missing patterns are reported in the dialog.

![Brush tip and canvas texture with separate PNG export buttons](docs/screenshots/textur-en.png)

**Returning to v0.7.0.** Close FX and save the current `library.json` separately. Restore the pre-migration backup as `library.json` before starting the previous EXE. The backup has a unique suffix if the original filename was already in use. The earlier copy excludes any favorites and tags added later.

The FX stroke preview continues to use its own settings. [ABR tests, limitations and migration](docs/abr-format-check.md)

### Convert Photoshop presets to Krita (v0.9.0 and later)

Check your version in **About**. Raster tips are supported from v0.9.0 and computed round and elliptical tips from v0.10.0. Upgrading from v0.9.0 keeps the same library format.

1. Open a modern ABR file in **Brush presets**. Filter by name or source if needed. Select a Photoshop card and choose **Convert to Krita…**.
2. Select a row to inspect it. Use the checkboxes to choose which visible ABR presets to export. **All available** selects all eligible search results.
3. Compare the Photoshop and Krita values. For supported dual brushes, toggle **Use second tip as a mask** per preset. Readable textures are preserved independently. With high scatter, short strokes may be blank. The totals at the bottom count approximated, omitted and unrecognized values across all checked presets. Hover over the totals to see the affected properties. Confirm the limitations for the entire selection. Changing the selection resets the confirmation.
4. Save a single preset as `.kpp` or a collection as `.bundle`. In Krita, import the KPP through Manage Resources or the bundle through **Settings → Manage Resource Libraries**. Select the preset and try a stroke.

**Dynamics from v0.12.0.** FX approximates size and angle jitter and scatter up to 500%. Pen pressure uses readable minimum size and opacity settings. Flow stays constant. Try light and firm pressure in Krita.

**Computed tips.** You can edit the shape in Krita. FX transfers diameter, roundness, angle and spacing. Hardness is approximate, so check the edge of the tip with a test stroke. Missing required shape settings and unresolved image masks keep a preset blocked.

![Dual brush with an optional mask](docs/screenshots/krita-dual-en.png)

FX works locally and can write the files without a Krita installation. [Supported settings, limitations and drawing tests](docs/krita-export.en.md)

### Open Clip Studio Paint brushes (v0.8.0 and later)

1. Use **Open brushes** or drag one or more `.sut` files into the window. Under **Brush presets**, search by brush name or source file. Each card identifies the available tool icon or material thumbnail.
2. Select a card to see its tips, textures and references. Click a resource image to zoom or use **PNG** to save it at original size. Previews are excluded from export. Brushes with missing or unreadable materials keep their cards.
3. Use **Tip gallery** for batch export, stroke comparison, custom packs and OpenRaster. Favorites and tags in **My library** apply to the entire preset. In mixed imports only Procreate brushes can be selected for Procreate sets.

FX reads individual SUT presets with the Windows library `winsqlite3.dll`. Verified materials include alpha masks, grayscale and color images with transparency. For active dual brushes, FX lists the secondary tips and textures separately. If material paths are missing, FX labels unique matches based on material type and filename. The stroke preview uses FX settings. [Samples, limitations and pixel comparison](docs/sut-format-check.md)

### Open Krita brushes (v0.8.0 and later)

1. Open individual `.kpp` files or entire `.bundle` archives. **Brush presets** shows the KPP thumbnail, preset name and path inside the bundle.
2. Select a card to see stored tips, textures and active masking brushes separately. Generated tips and missing or ambiguous references keep their cards. The thumbnail is for display only.
3. Use **PNG** to save available raster images at original size, or open **Tip gallery** for comparisons, custom packs and OpenRaster. In **My library**, favorites and tags apply to each preset individually, even when two presets share a tip.

FX does not emulate Krita’s painting engine. [Test files, limitations and pixel comparison](docs/krita-format-check.md)

### Select Procreate brushes and save a new set

![Procreate brushes from two files, showing the selected brush’s shape and grain and the order for the new set](docs/screenshots/procreate-pinsel.png)

1. Open one or more `.brush` or `.brushset` files. **Procreate brushes** shows a card for each brush with its name, source file and embedded stroke preview when available. **Find brushes** searches brush names and source filenames.
2. Select a card to inspect its **Shape**, **Grain** and the **Second tip** of a dual brush. Click a resource image to zoom or **PNG** to export it at its original size. For built-in resources, FX shows the Procreate library reference. Brushes without an embedded shape can also be marked.
3. Check the brushes you want. Open additional files to extend your selection. Enter a **New Procreate set name**. Select a row in the export order and use **↑** or **↓** to move it.
4. Click **Export set**. FX checks the selected original archives before opening the save dialog. If a brush cannot be copied, FX identifies the brush, source and reason. The resulting `.brushset` contains the original settings, library references, previews and dual-brush data. Brushes with the same name keep separate entries.

Use **Tip gallery** for individual resource images, stroke comparison, batch export, FX packs and OpenRaster. Click **Procreate brushes** to return to your set selection. The Windows round trip covers three original sources. Import and drawing on an iPad are pending. [Format check and acceptance results](docs/procreate-format-check.md)

You can sort the gallery by name or image size. Marks persist when you search, filter or sort. **Clear library** returns to the drop zone and keeps the tips already in **My Pack**. The theme and language controls at the top let you switch between light and dark and between English and German. The app remembers both settings.

| Single and batch export | Output |
| --- | --- |
| PNG and TIFF | Image with transparency |
| WebP | Lossless image with transparency |
| JPEG and BMP | Image on a white background |
| GBR | GIMP tip with a brush name and spacing, stored as an opacity mask or in color with alpha |

<a id="eigenes-brush-pack-zusammenstellen"></a>

## Build your own brush pack

Use **Add to pack** for the current tip or **Add marked to pack** for several tips at once. Open more files to add to your selection. In **My Pack**, you can rename, reorder and remove tips. When two or more entries have identical dimensions and pixels, each row names another matching tip. You can select and export each preset separately.

- **Save project** stores an editable `.fxbrushpack` with the tips at their original sizes, their order and the export settings. **Open project** restores the pack even if the source files are unavailable.
- **Export preview sheet** creates a numbered PNG overview with names and original dimensions. Packs with more than 60 tips produce a ZIP containing several PNG pages.
- **Export pack** writes files for use in other programs. Choose the pack format and the resolution.

![My Pack in the dark theme with labels for matching pixels and buttons to save or open the project](docs/screenshots/eigenes-pack.png)

| Pack format | Output |
| --- | --- |
| ZIP | Individual PNG, WebP, TIFF, JPEG, BMP or GBR files |
| ABR v2 | Legacy Photoshop brush file for raster masks with tip spacing |
| GIH | GIMP brush pipe that cycles through mask or color tips as you paint |
| OpenRaster (.ora) | Editable image with a named layer for each tip. The first tip in the pack is the top layer. |

For PhotoCraft, open **My Pack**, choose **OpenRaster (.ora)** under **Pack format**, then click **Export pack**. The tips are centered on a transparent canvas sized to the widest and tallest tips at the selected resolution. The exporter trims transparent borders from each layer and saves its position. In PhotoCraft you can select, hide and move each layer independently.

<a id="tastenkürzel"></a>

## Keyboard shortcuts

| Shortcut | Action |
| --- | --- |
| **Ctrl+O** | Open a brush file |
| **Ctrl+F** | Search brushes |
| **Ctrl+S** | Save the current tip |
| **Ctrl+click** | Toggle a tile’s export mark |
| **Ctrl+A** in the gallery | Mark all visible tips |

<details>
<summary>Format details and size limits</summary>

- **ABR import.** Reads embedded raster tips from ABR 1 and 2, and from ABR 6, 7, 9 and 10 with subversions 1 and 2. Supports raw and PackBits-compressed 1-, 8- and 16-bit masks. Image export converts 16-bit masks to 8-bit opacity. Shared masks appear once in the gallery. ABR 1 and 2 and files without readable presets still open in the tip gallery. Import notes identify skipped entries.
- **GBR and GIH.** GBR 1 and 2 support masks and RGBA tips. The viewer converts CinePaint GBR 3 with format identifier 18 to 8-bit opacity. GIH tips appear in file order. Exporting one preserves its position in the filename, for example `002 - Blatt.webp`. The viewer writes GBR 2 with up to 255 UTF-8 bytes for the brush name. Spacing defaults to 25% when the source omits it. [GBR specification](https://developer.gimp.org/core/standards/gbr/) · [GIH specification](https://developer.gimp.org/core/standards/gih/)
- **Resolution.** Each tip can have up to 16,384 pixels per side and 64 mebipixels in total. GBR and GIH allow up to 10,000 pixels per side. Upscaling interpolates pixels from the source image. Import allows up to 512 MiB of resident image data. FX loads ABR masks on demand.
- **Filenames.** Batch export adds a numbered suffix when a filename is already in use. ZIP packs number entries in pack order.

</details>

<a id="aus-dem-quellcode-bauen"></a>

## Build from source

Run this command from the project directory in Windows PowerShell. It uses the C# compiler included with .NET Framework and writes `dist/FX Brush Viewer.exe`.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

The tests cover import, image export, scaling, drag-and-drop, update checks and pack export. The WebP test uses FFmpeg as an independent decoder.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\Test-Abr.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-AbrPresets.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\Test-Gimp.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Procreate.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Sut.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Krita.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-KritaExport.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-ImageExport.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Workbench.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Catalog.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-Update.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-PortableUpdate.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\tests\Test-BrushPack.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\Test-WebP.ps1
```

The Procreate format report lists the two individual brushes and the set used to check import and export. [Procreate format report](docs/procreate-format-check.md)

[Roadmap and acceptance criteria](docs/roadmap.en.md)

<a id="lizenz"></a>

## License

FX Brush Viewer is available under the [MIT license](LICENSE).
