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
} finally {
    foreach ($file in [IO.Directory]::EnumerateFiles($directory)) { [IO.File]::Delete($file) }
    [IO.Directory]::Delete($directory)
}
