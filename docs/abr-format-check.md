# Photoshop ABR presets and masks

**English** · [Deutsch](abr-formatpruefung.md) · [Guide](../README.md)

## Large ABR files · 14 December 2026

FX checks mask headers and PackBits runs when opening a file. The index records offsets and checksums for the image blocks. All open ABR files share up to 96 MiB for masks and 48 MiB for previews. Windows, active images and output require additional memory. FX does not keep a persistent image cache.

[TestAbr.cs](../tests/TestAbr.cs) generates compressed collections that expand to one byte below 512 MiB, exactly 512 MiB, one byte above it, 1 GiB and 2 GiB. Local checks cover random access, invalid runs, cancellation, cache release, missing or modified files and adding tips to a pack. [Test-AbrPresets.ps1](../tests/Test-AbrPresets.ps1) checks multiple sources and separate limits for entry count and resident images. The pack size limit still applies.

## Windows verification · 12 December 2026

Six real ABR 6.2 files yielded 217 presets and 105 masks. In file A, three presets shared a mask at 1%, 50% and 60% spacing. Each stored mask counts once. The last column counts active dual brushes including computed secondary tips.

| File | Presets | Masks | Dual brushes |
| --- | ---: | ---: | ---: |
| A | 12 | 3 | 8 |
| B | 10 | 9 | 10 |
| C | 24 | 17 | 1 |
| D | 77 | 28 | 54 |
| E | 41 | 19 | 24 |
| F | 53 | 29 | 45 |
| **Σ** | **217** | **105** | **142** |

A separate Python reader parsed descriptors and sample blocks. Names, order, spacing and mappings for primary and active secondary tips matched. Active pattern references were compared by ID. Pillow decoded the PackBits data and the original-size PNGs exported by FX. For all 105 images the dimensions and SHA-256 digest of the decoded 8-bit alpha channel matched the reference. Three masks were uncompressed. The repository excludes the six original files.

With v0.8.0, all 105 masks were exported to a fresh folder and overwritten three times in place. File hashes matched across all four runs. A previously observed write error did not recur. Its cause remains unknown.

## Available information

- ABR 6, 7, 9 and 10 with subversion 1 or 2 can store presets in `desc`. FX links `Brsh/sampledData` to a unique ID in `samp`. Missing or ambiguous references stay visible. The tip gallery includes readable masks without a preset.
- Where available, FX shows spacing, diameter, angle, roundness, hardness and selected scattering, shape dynamics and transfer values. It can identify pen pressure for size and opacity when the corresponding dynamics are enabled. The [brushkit field reference](https://docs.rs/brushkit-abr/latest/brushkit_abr/struct.BrushDescriptor.html) provides a cross-check. FX verifies units. Missing or unusable spacing appears as **25 % · FX fallback**. Standalone modern masks in the gallery continue to use 25% for tip-based output.
- A simulated round shape requires diameter, angle, roundness and hardness. Only stored raster images are eligible for PNG export. Preview and PNG export are available for [supported patterns](krita-export.en.md). FX loads originals on demand and shares caches with masks (96 MiB for originals, 48 MiB for previews). Coverage excludes some tool options, unknown dynamics, special bristle shapes and the complete group hierarchy. An unknown value type can interrupt the rest of a descriptor block. Previously completed presets and readable masks remain available.
- These tests cover file data and image export. A direct comparison in Photoshop and matching stroke behavior remain unverified. [Conversion to Krita](krita-export.en.md) is covered separately.

## Library and tests

FX reindexes old ABR entries even when the file is unchanged. Automatic migration of a mask favorite requires a unique match and a complete import. Neither position nor the old display name resolves a choice between multiple candidates. Subsequent scans identify each preset by the SHA-256 digest of its descriptor. Position distinguishes identical descriptors only within the same unchanged file and index version. Edited settings can require a manual assignment.

The migration backup gets a unique suffix if the name already exists. To revert, close the app, save the current library separately, copy the backup into the library folder as `library.json` and open that copy with the earlier app version.

After [building](../README.md), run [Test-Abr.ps1](../tests/Test-Abr.ps1) and [Test-AbrPresets.ps1](../tests/Test-AbrPresets.ps1). They check existing mask formats and eight [reproducible examples](../tests/make-abr-fixtures.py) covering reordered blocks and presets, identical entries, incomplete data, active secondary tips, simulation and references. The isolated library tests verify backup, selection, tagging, moves and direct opening. UI checks cover German and English and the light and dark Atelier themes.
