$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing, System.IO.Compression
$project = Split-Path -Parent $PSScriptRoot
$assembly = [Reflection.Assembly]::LoadFrom((Join-Path $project 'dist\FX Brush Viewer.exe'))
$writer = $assembly.GetType('BrushViewer.BrushPackFiles').GetMethod('Save', [Reflection.BindingFlags]'Static,NonPublic')
$formats = $assembly.GetType('BrushViewer.PackFormat')
$directory = Join-Path ([IO.Path]::GetTempPath()) ('FXBrushPackTest-' + [Guid]::NewGuid().ToString('N'))
$null = [IO.Directory]::CreateDirectory($directory)

function Assert-Test([bool] $ok, [string] $message) {
    if (!$ok) { throw $message }
}

function New-Tip([string] $name, [int] $width, [int] $height, [byte[]] $alpha, [byte[]] $bgra) {
    $tip = [BrushViewer.BrushTip]::new()
    $tip.Name = $name
    $tip.Width = $width
    $tip.Height = $height
    $tip.Spacing = 37
    $tip.Alpha = $alpha
    $tip.Bgra = $bgra
    return $tip
}

function Save-Pack([BrushViewer.BrushTip[]] $tips, [string] $path, [string] $format, [BrushViewer.BrushImageFormat] $imageFormat,
                   [int] $edge, [bool] $overwrite = $false, [object] $progress = $null, [Threading.CancellationToken] $token = [Threading.CancellationToken]::None) {
    $parameters = [object[]]::new(9)
    $parameters[0] = $tips
    $parameters[1] = 'Test Pack'
    $parameters[2] = $path.PSObject.BaseObject
    $parameters[3] = [Enum]::Parse($formats, $format)
    $parameters[4] = $imageFormat
    $parameters[5] = $edge
    $parameters[6] = $overwrite
    $parameters[7] = $token
    $parameters[8] = $progress
    $writer.Invoke($null, $parameters)
}

Add-Type -TypeDefinition @'
using System;
using System.Threading;

public sealed class CancelPackAfterFirstTip : IProgress<int>
{
    private readonly CancellationTokenSource source;
    public CancelPackAfterFirstTip(CancellationTokenSource source) { this.source = source; }
    public void Report(int count) { if (count == 1) source.Cancel(); }
}
'@

try {
    $mask = New-Tip 'Kante' 4 1 @(0,100,200,255) $null
    $upright = New-Tip 'Kante' 1 4 @(255,200,100,0) $null
    # The fully transparent red pixel must not introduce red into the visible blue edge.
    $color = New-Tip 'Tinte' 2 1 $null @(0,0,255,0, 255,0,0,255)
    Assert-Test ([object]::ReferenceEquals($color, [BrushViewer.BrushScaling]::Resize($color, 0))) 'original dimensions must preserve hidden RGB exactly'
    $sharp = [BrushViewer.BrushScaling]::Resize($mask, 128)
    Assert-Test ($sharp.Width -eq 128 -and $sharp.Height -eq 32 -and $sharp.Spacing -eq 37) 'scaled mask dimensions, aspect ratio and spacing'
    Assert-Test ($sharp.Alpha[0] -eq 0 -and $sharp.Alpha[127] -eq 255) 'mask endpoints retained'
    for ($x = 1; $x -lt $sharp.Width; $x++) {
        Assert-Test ($sharp.Alpha[$x] -ge $sharp.Alpha[$x - 1]) 'cubic mask edge rings'
    }
    $reduced = [BrushViewer.BrushScaling]::Resize($mask, 2)
    Assert-Test (($reduced.Alpha -join ',') -eq '50,228') 'area reduction preserves coverage'
    $scaledColor = [BrushViewer.BrushScaling]::Resize($color, 64)
    $partial = 0
    for ($i = 0; $i -lt $scaledColor.Bgra.Length; $i += 4) {
        $alpha = $scaledColor.Bgra[$i + 3]
        if ($alpha -eq 0) { continue }
        Assert-Test ($scaledColor.Bgra[$i] -eq 255 -and $scaledColor.Bgra[$i + 1] -eq 0 -and $scaledColor.Bgra[$i + 2] -eq 0) 'transparent source color leaked into a resampled edge'
        if ($alpha -lt 255) { $partial++ }
    }
    Assert-Test ($partial -gt 0 -and ($color.Bgra -join ',') -eq '0,0,255,0,255,0,0,255') 'smooth transition leaves the source untouched'
    Write-Output 'OK: proportional scaling, bounded mask edges, area reduction and premultiplied color edges.'

    $abr = Join-Path $directory 'Masken.abr'
    Save-Pack @($mask,$upright) $abr 'Abr' 'Png' 64
    $abrResult = [BrushViewer.BrushFiles]::Read($abr)
    Assert-Test ($abrResult.Warnings.Count -eq 0 -and $abrResult.Brushes.Count -eq 2) 'legacy ABR pack roundtrip'
    Assert-Test ($abrResult.Brushes[0].Width -eq 64 -and $abrResult.Brushes[1].Height -eq 64 -and
        $abrResult.Brushes[1].Name -eq $upright.Name -and $abrResult.Brushes[1].Spacing -eq 37) 'ABR dimensions, metadata and insertion order'

    $gih = Join-Path $directory 'Gemischt.gih'
    Save-Pack @($upright,$color) $gih 'Gih' 'Gbr' 64
    $gihResult = [BrushViewer.BrushFiles]::Read($gih)
    Assert-Test ($gihResult.Warnings.Count -eq 0 -and $gihResult.Brushes.Count -eq 2 -and $gihResult.Brushes[0].Height -eq 64) 'mixed mask and color GIH roundtrip'
    Assert-Test ([Convert]::ToBase64String($gihResult.Brushes[1].Bgra) -eq [Convert]::ToBase64String($scaledColor.Bgra)) 'GIH retains scaled color and alpha'

    foreach ($format in 'Png', 'Tiff') {
        $zipPath = Join-Path $directory "$format.zip"
        Save-Pack @($mask,$upright) $zipPath 'Zip' $format 64
        $file = [IO.File]::OpenRead($zipPath)
        try {
            $zip = [IO.Compression.ZipArchive]::new($file, [IO.Compression.ZipArchiveMode]::Read, $true)
            try {
                $ext = if ($format -eq 'Png') { 'png' } else { 'tif' }
                Assert-Test (($zip.Entries.Name -join ',') -eq "001 - Kante.$ext,002 - Kante.$ext") 'ZIP keeps duplicate names as distinct ordered entries'
                $stream = $zip.Entries[1].Open()
                $bytes = [IO.MemoryStream]::new()
                try {
                    $stream.CopyTo($bytes)
                    $bytes.Position = 0
                    $image = [Drawing.Bitmap]::new($bytes)
                    try { Assert-Test ($image.Width -eq 16 -and $image.Height -eq 64) 'scaled dimensions inside ZIP' }
                    finally { $image.Dispose() }
                } finally { $stream.Dispose(); $bytes.Dispose() }
            } finally { $zip.Dispose() }
        } finally { $file.Dispose() }
    }
    Write-Output 'OK: scaled ZIP, ABR and GIH packs with order, dimensions, metadata and mixed color support.'

    $oraPath = Join-Path $directory 'Layers.ora'
    $empty = New-Tip 'Leer' 4 1 @(0,0,0,0) $null
    Save-Pack @($mask,$color,$empty) $oraPath 'Ora' 'Png' 0
    $archiveBytes = [IO.File]::ReadAllBytes($oraPath)
    Assert-Test ([BitConverter]::ToUInt16($archiveBytes,8) -eq 0) 'ORA mimetype uses the STORED method'
    $file = [IO.File]::OpenRead($oraPath)
    try {
        $zip = [IO.Compression.ZipArchive]::new($file, 'Read', $true)
        try {
            Assert-Test ($zip.Entries[0].FullName -ceq 'mimetype') 'mimetype is the first entry'
            $read = [IO.StreamReader]::new($zip.Entries[0].Open())
            try { Assert-Test ($read.ReadToEnd() -ceq 'image/openraster') 'exact MIME type' } finally { $read.Dispose() }
            $xml = [xml]::new()
            $stream = $zip.GetEntry('stack.xml').Open()
            try { $xml.Load($stream) } finally { $stream.Dispose() }
            $layers = $xml.image.stack.layer
            Assert-Test (($layers.name -join ',') -ceq 'Kante,Tinte,Leer' -and $xml.image.w -eq 4 -and $xml.image.h -eq 1) 'canvas and top-to-bottom order'
            Assert-Test ($layers[0].x -eq 1 -and $layers[1].x -eq 2 -and $layers[1].y -eq 0) 'trim preserves centered placement'
            $expectedWidths = @(3,1,1,4,4)
            $paths = @($layers.src) + @('mergedimage.png','Thumbnails/thumbnail.png')
            for ($i = 0; $i -lt $paths.Count; $i++) {
                $stream = $zip.GetEntry($paths[$i]).Open()
                $buffer = [IO.MemoryStream]::new()
                try {
                    $stream.CopyTo($buffer); $buffer.Position = 0
                    $image = [Drawing.Bitmap]::new($buffer)
                    try {
                        Assert-Test ($image.Width -eq $expectedWidths[$i] -and $image.Height -eq 1) 'compact PNG dimensions'
                        if ($i -eq 2) { Assert-Test ($image.GetPixel(0,0).A -eq 0) 'empty layer remains transparent' }
                        if ($i -ge 3) {
                            Assert-Test ($image.GetPixel(0,0).A -eq 0 -and $image.GetPixel(1,0).A -eq 100 -and
                                $image.GetPixel(2,0).B -eq 55 -and $image.GetPixel(2,0).A -eq 255) 'source-over preview matches mask over color'
                        }
                    } finally { $image.Dispose() }
                } finally { $buffer.Dispose(); $stream.Dispose() }
            }
        } finally { $zip.Dispose() }
    } finally { $file.Dispose() }
    Write-Output 'OK: OpenRaster layer order, cropped offsets, empty layers, transparency, merged image and thumbnail.'

    $before = [IO.File]::ReadAllBytes($gih)
    $cancel = [Threading.CancellationTokenSource]::new()
    try {
        $cancelled = $false
        try { Save-Pack @($color,$upright) $gih 'Gih' 'Gbr' 64 $true ([CancelPackAfterFirstTip]::new($cancel)) $cancel.Token }
        catch { $cancelled = $_.Exception.GetBaseException() -is [OperationCanceledException]; if (!$cancelled) { throw } }
        Assert-Test ($cancelled -and [Convert]::ToBase64String([IO.File]::ReadAllBytes($gih)) -eq [Convert]::ToBase64String($before)) 'cancelled pack export must preserve the existing file'
        Assert-Test ([IO.Directory]::GetFiles($directory, '*.tmp').Length -eq 0) 'temporary pack files removed after cancel'
    } finally { $cancel.Dispose() }
    Write-Output 'OK: cancelled export leaves the previously saved pack intact.'

    $instance = [Reflection.BindingFlags]'Instance,NonPublic'
    $static = [Reflection.BindingFlags]'Static,NonPublic'
    $packType = $assembly.GetType('BrushViewer.BrushPack')
    $projectType = $assembly.GetType('BrushViewer.PackProject')
    $pack = [Activator]::CreateInstance($packType, $true)
    $entryConstructor = [BrushViewer.BrushEntry].GetConstructor($instance, $null,
        [type[]]@([BrushViewer.BrushTip], [int], [int], [string], [bool], [string]), $null)
    $missingSource = Join-Path $directory 'Nicht mehr vorhandene Quelle.abr'
    $entries = [BrushViewer.BrushEntry[]]@(
        $entryConstructor.Invoke(@($mask, 0, 0, $missingSource.PSObject.BaseObject, $true, $null))
        $entryConstructor.Invoke(@($color, 1, 0, $missingSource.PSObject.BaseObject, $true, $null))
    )
    $add = $packType.GetMethod('Add', $instance)
    Assert-Test ($add.Invoke($pack, (,$entries)) -eq 2) 'pack collects both source tips'
    $items = $packType.GetField('Items', $instance).GetValue($pack)
    $colorItem = @($items)[1]
    $packType.GetMethod('Move', $instance).Invoke($pack, @($colorItem, -1))
    $packType.GetMethod('Rename', $instance).Invoke($pack, @($colorItem, 'Tinte – neu'))
    $packType.GetProperty('Name', $instance).SetValue($pack, 'Atelier-Test')
    $packType.GetProperty('Resolution', $instance).SetValue($pack, '2048')
    $packType.GetProperty('FormatIndex', $instance).SetValue($pack, 8)
    $project = $projectType.GetConstructor($instance, $null, [type[]]@($packType), $null).Invoke(@($pack))
    $projectPath = Join-Path $directory 'Atelier.fxbrushpack'
    $projectType.GetMethod('Save', $instance).Invoke($project, @($projectPath.PSObject.BaseObject, $false, [Threading.CancellationToken]::None, $null))
    $loaded = $projectType.GetMethod('Read', $static).Invoke($null, @($projectPath.PSObject.BaseObject, [Threading.CancellationToken]::None))
    $freshPack = [Activator]::CreateInstance($packType, $true)
    $packType.GetMethod('Load', $instance).Invoke($freshPack, @($loaded, $projectPath.PSObject.BaseObject))
    $loadedItems = @($packType.GetField('Items', $instance).GetValue($freshPack))
    $tipProperty = $loadedItems[0].GetType().GetProperty('Tip', $instance)
    $loadedTips = [BrushViewer.BrushTip[]]@($loadedItems | ForEach-Object { $tipProperty.GetValue($_) })
    Assert-Test ($loadedItems.Count -eq 2 -and $loadedItems[0].Name -eq 'Tinte – neu' -and
        $loadedItems[1].Name -eq $mask.Name -and $loadedItems[0].SourcePath -eq [IO.Path]::GetFileName($missingSource)) 'project restores order, names and source labels without exposing local paths'
    Assert-Test (($loadedTips[0].Bgra -join ',') -eq ($color.Bgra -join ',') -and
        ($loadedTips[1].Alpha -join ',') -eq ($mask.Alpha -join ',') -and $loadedTips[1].Spacing -eq $mask.Spacing) 'project stores original color and mask pixels'
    Assert-Test ($packType.GetProperty('Name', $instance).GetValue($freshPack) -eq 'Atelier-Test' -and
        $packType.GetProperty('Resolution', $instance).GetValue($freshPack) -eq '2048' -and
        $packType.GetProperty('FormatIndex', $instance).GetValue($freshPack) -eq 8 -and
        !$packType.GetProperty('IsDirty', $instance).GetValue($freshPack)) 'project restores export settings'
    Assert-Test ($add.Invoke($freshPack, (,$entries)) -eq 0 -and $color.Name -eq 'Tinte') 'reloaded tips deduplicate and rename leaves source alone'
    Write-Output 'OK: portable pack project restores embedded pixels, order, custom names and export settings.'

    # Reimport the same original pixels through two independent file readers.
    $originalAbr = Join-Path $directory 'Original.abr'
    $originalPng = Join-Path $directory 'Raster.png'
    Save-Pack @($mask) $originalAbr 'Abr' 'Png' 0
    [BrushViewer.BrushImages]::Save($mask, $originalPng, 'Png', $false)
    $maskTip = [BrushViewer.BrushFiles]::Read($originalAbr).Brushes[0]
    $pngTip = [BrushViewer.BrushFiles]::Read($originalPng).Brushes[0]
    $pixelPack = [Activator]::CreateInstance($packType, $true)
    $pixelEntries = [BrushViewer.BrushEntry[]]@(
        $entryConstructor.Invoke(@($maskTip, 0, 0, $originalAbr.PSObject.BaseObject, $true, $null))
        $entryConstructor.Invoke(@($pngTip, 0, 0, $originalPng.PSObject.BaseObject, $true, $null))
    )
    Assert-Test ($add.Invoke($pixelPack, (,$pixelEntries)) -eq 2 -and $add.Invoke($pixelPack, (,$pixelEntries)) -eq 0) 'unique sources retained exactly once'
    $rows = $packType.GetField('Items', $instance).GetValue($pixelPack)
    Assert-Test ($rows[0].PixelMatchHint -ceq "Pixelgleich mit $($pngTip.Name)" -and $rows[1].PixelMatchHint -ceq "Pixelgleich mit $($maskTip.Name)") 'ABR mask matches its full-color PNG export in both rows'
    $packType.GetMethod('Rename', $instance).Invoke($pixelPack, @($rows[1], 'Raster B'))
    Assert-Test ($rows[0].PixelMatchHint -ceq 'Pixelgleich mit Raster B') 'peer follows pack name'
    $pixelProject = $projectType.GetConstructor($instance, $null, [type[]]@($packType), $null).Invoke(@($pixelPack))
    $pixelPath = (Join-Path $directory 'Pixels.fxbrushpack').PSObject.BaseObject
    $projectType.GetMethod('Save', $instance).Invoke($pixelProject, @($pixelPath, $false, [Threading.CancellationToken]::None, $null))
    $reopened = $projectType.GetMethod('Read', $static).Invoke($null, @($pixelPath, [Threading.CancellationToken]::None))
    $packType.GetMethod('Load', $instance).Invoke($pixelPack, @($reopened, $pixelPath))
    Assert-Test ($rows.Count -eq 2 -and $rows[0].PixelMatchHint -ceq "Pixelgleich mit $($rows[1].Name)" -and $rows[1].PixelMatchHint -ceq "Pixelgleich mit $($rows[0].Name)") 'project rebuilds mutual matches'
    $exportTips = [BrushViewer.BrushTip[]]@($rows | ForEach-Object { $tipProperty.GetValue($_) })
    $exportPath = Join-Path $directory 'Pixelpaare.gih'
    Save-Pack $exportTips $exportPath 'Gih' 'Gbr' 0
    $exported = [BrushViewer.BrushFiles]::Read($exportPath).Brushes
    Assert-Test ($exported.Count -eq 2 -and $exported[0].Name -ceq $maskTip.Name -and $exported[1].Name -ceq 'Raster B') 'matching presets exported independently'
    $third = New-Tip 'Preset C' 4 1 $mask.Alpha $null
    $third.Spacing = 81
    $near = New-Tip 'One pixel' 4 1 @(0,100,201,255) $null
    $reshaped = New-Tip 'Two rows' 2 2 $mask.Alpha $null
    $hiddenColor = New-Tip 'Hidden RGB' 4 1 $null $pngTip.Bgra.Clone()
    $hiddenColor.Bgra[0] = 1
    $extras = [BrushViewer.BrushEntry[]]@(foreach ($tip in $third,$near,$reshaped,$hiddenColor) {
        $entryConstructor.Invoke(@($tip, 0, 0, $tip.Name, $true, $null))
    })
    Assert-Test ($add.Invoke($pixelPack, (,$extras)) -eq 4) 'all variations independently selectable'
    Assert-Test ($rows[2].PixelMatchHint -and !$rows[3].PixelMatchHint -and !$rows[4].PixelMatchHint -and !$rows[5].PixelMatchHint) 'spacing ignored while one pixel, dimensions and hidden color distinguish tips'
    $remove = $packType.GetMethod('Remove', $instance)
    $remove.Invoke($pixelPack, @($rows[0]))
    Assert-Test ($rows[0].PixelMatchHint -ceq "Pixelgleich mit $($rows[1].Name)" -and $rows[1].PixelMatchHint -ceq "Pixelgleich mit $($rows[0].Name)") 'removing one of three keeps both remaining matches'
    $remove.Invoke($pixelPack, @($rows[1]))
    Assert-Test (!$rows[0].PixelMatchHint) 'last surviving row loses its hint'
    Write-Output 'OK: cross-format pixel matches, single-pixel differences, names, project reload, independent export and removal.'

    $sheet = $assembly.GetType('BrushViewer.PackPreviewSheet').GetMethod('Save', $static)
    $sheetPath = Join-Path $directory 'Vorschau.png'
    $sheet.Invoke($null, @($loadedTips, 'Atelier-Test', $sheetPath.PSObject.BaseObject, $false, [Threading.CancellationToken]::None, $null))
    $page = [Drawing.Bitmap]::new($sheetPath)
    try { Assert-Test ($page.Width -gt 300 -and $page.Height -gt 160) 'sheet is a readable PNG' }
    finally { $page.Dispose() }
    $sheetZip = Join-Path $directory 'Vorschau.zip'
    $manyTips = [BrushViewer.BrushTip[]]@(1..61 | ForEach-Object { $loadedTips[0] })
    $sheet.Invoke($null, @($manyTips, 'Atelier-Test', $sheetZip.PSObject.BaseObject, $false, [Threading.CancellationToken]::None, $null))
    $file = [IO.File]::OpenRead($sheetZip)
    try {
        $zip = [IO.Compression.ZipArchive]::new($file, [IO.Compression.ZipArchiveMode]::Read)
        try {
            Assert-Test (($zip.Entries.Name -join ',') -eq 'Vorschaubogen-001.png,Vorschaubogen-002.png') 'large sheet includes all numbered PNG pages'
        } finally { $zip.Dispose() }
    } finally { $file.Dispose() }
    Write-Output 'OK: PNG contact sheet and paginated ZIP contact sheet.'
} finally {
    foreach ($file in [IO.Directory]::EnumerateFiles($directory)) { [IO.File]::Delete($file) }
    [IO.Directory]::Delete($directory)
}
