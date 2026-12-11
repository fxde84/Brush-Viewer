# Procreate brush format report

**English** · [Deutsch](procreate-formatpruefung.md)

We examined two individual brushes and a set of six brushes. When the archive contained a shape or grain image, we could extract it separately and preserve its pixels exactly.

| Test file | Shape | Grain |
| --- | --- | --- |
| `Monopixel.brush` | 1 × 1 pixel | Reference to `Brush-Preset-Blank.png` |
| `Canvas.brush` | Reference to `Brush-Preset-Hard.png` | Reference to `Brush-Preset-Canvas.jpg` |
| `cats-basics.brushset` | Six 2048 × 2048 primary shapes and one additional 1002 × 1002 shape for a dual brush | Three images (two at 2048 × 2048 and one at 500 × 500). The other primary brushes refer to a built-in default grain. |

The individual brush files come from vtf6259 and aptcraft. The set comes from Catherine’s Basic Procreate Brushes. [Monopixel](https://github.com/vtf6259/procreate-brushes/blob/a5a61b582274949960361d5c36493fa3b8c1a48d/Monopixel.brush) · [Canvas](https://github.com/aptcraft/FreeProcreateBrushes/blob/c20575efe02643d05b41da8caa58381159a8740e/texture/Canvas.brush) · [Catherine’s Basic Procreate Brushes](https://coborski.itch.io/catherines-basic-procreate-brushes)

## How we checked the files

1. Read the ZIP directory of each file. In both individual brushes, resources are at the archive root. In the set, the `brushes` field in `brushset.plist` gives the order of the six brush folders.
2. Check `Shape.png`, `Grain.png` and the `bundledShapePath` and `bundledGrainPath` references in the root object of each `Brush.archive`. For the dual brush, `Sub01/Shape.png` holds the second shape.
3. Open the eight embedded shapes and three grains with both Pillow and the Windows WPF image decoder. The checksums of the decoded pixels matched in all eleven comparisons. Images stored separately at `QuickLook/Thumbnail.png` show brush previews.

## Results in FX Brush Viewer 0.5.0-dev

The viewer opened all three files. The eight shapes and three grains exported to PNG at original size had exactly the same decoded RGBA pixels as the embedded images. For `Canvas.brush`, the import notes displayed the names of the referenced library images and the QuickLook preview.

PhotoCraft 0.24.4 opened an OpenRaster export of all eleven resources as eleven named pixel layers on a 2048 × 2048 canvas. We used the PhotoCraft CLI to move the top layer five pixels right and seven pixels down, then saved and reopened the document. The layer names and order were preserved, and all ten other layers kept their original positions.

## Native set export acceptance

The Windows test builds **FX Atelier** from three sources and reopens it in FX. The brush order is **Graphite ink** (a dual brush from Cat’s Basics), **Canvas** (built-in shape and grain), **Monopixel** (embedded shape). The test checks the set name, brush names, order, previews and resources. All 24 copied files match their originals by SHA-256, including the settings and resources for both tips and the supplied reset data.

Automated tests also cover brushes from different sets with identical names and folder IDs, changed sources and damaged archive entries. The UI test covers opening multiple files, searching, ordering the export and switching to the tip gallery.

**iPad acceptance pending.** In Procreate’s brush library, use **Import from Files** to open `FX Atelier.brushset`. Check the set name and brush order above. Draw with each brush and compare the dual brush with its original. [Procreate import handbook](https://help.procreate.com/procreate/handbook/5.4/brushes/brushes-share)
