$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
$project = Split-Path -Parent $PSScriptRoot
$app = [Reflection.Assembly]::LoadFrom((Join-Path $project 'dist\FX Brush Viewer.exe'))
$directory = Join-Path ([IO.Path]::GetTempPath()) ('FXProcreateTest-' + [guid]::NewGuid().ToString('N'))
$null = [IO.Directory]::CreateDirectory($directory)

function Assert-Test([bool] $ok, [string] $message) {
    if (!$ok) { throw $message }
}

function New-Archive([string] $name, [Collections.IDictionary] $entries) {
    $path = Join-Path $directory $name
    $file = [IO.File]::Open($path, 'CreateNew')
    try {
        $zip = [IO.Compression.ZipArchive]::new($file, 'Create', $true)
        try {
            foreach ($key in $entries.Keys) {
                $stream = $zip.CreateEntry($key).Open()
                try { $stream.Write($entries[$key], 0, $entries[$key].Length) } finally { $stream.Dispose() }
            }
        } finally { $zip.Dispose() }
    } finally { $file.Dispose() }
    return $path
}

try {
    $tip = [BrushViewer.BrushTip]::new()
    $tip.Name = 'Test'; $tip.Width = 2; $tip.Height = 1
    $tip.Bgra = [byte[]]@(12,98,36,255,41,59,26,128)
    $pngPath = Join-Path $directory 'pixels.png'
    [BrushViewer.BrushImages]::Save($tip, $pngPath, 'Png', $false)
    $png = [IO.File]::ReadAllBytes($pngPath)

    # Minimal independent plistlib fixtures. The keyed archive's root references
    # name "Welle" and bundledGrainPath "Library-Grain.png" via object UIDs.
    $metadata = [Convert]::FromBase64String('YnBsaXN0MDDSAQIDDFgkb2JqZWN0c1QkdG9wpAQFCgtVJG51bGzSBgcICV8QEGJ1bmRsZWRHcmFpblBhdGhUbmFtZYADgAJVV2VsbGVfEBFMaWJyYXJ5LUdyYWluLnBuZ9ENDlRyb290gAEIDRYbICYrPkNFR01hZGkAAAAAAAABAQAAAAAAAAAPAAAAAAAAAAAAAAAAAAAAaw==')
    $entries = [ordered]@{
        'A/Shape.png' = $png; 'A/Grain.png' = $png; 'B/Brush.archive' = $metadata
        'B/Shape.png' = $png; 'B/Sub01/Shape.png' = $png; 'B/QuickLook/Thumbnail.png' = $png
        'B/Reset/Shape.png' = $png; 'B/Signature/SignaturePicture.png' = $png
    }
    $xml = [Text.Encoding]::UTF8.GetBytes('<plist><dict><key>brushes</key><array><string>B</string><string>A</string></array></dict></plist>')
    $binary = [Convert]::FromBase64String('YnBsaXN0MDDRAQJXYnJ1c2hlc6IDBFFCUUEICxMWGAAAAAAAAAEBAAAAAAAAAAUAAAAAAAAAAAAAAAAAAAAa')
    foreach ($kind in 'Xml','Binary') {
        $entries['brushset.plist'] = if ($kind -eq 'Xml') { $xml } else { $binary }
        $file = New-Archive "$kind.brushset" $entries
        Assert-Test ([BrushViewer.BrushFiles]::IsSupported($file)) 'brushset routing'
        $result = [BrushViewer.BrushFiles]::Read($file)
        Assert-Test ($result.Brushes.Count -eq 4 -and $result.Brushes[0].Name -like 'Welle*Form' -and
            $result.Brushes[1].Name -like 'Welle*Zweite*Form' -and $result.Brushes[2].Name -like 'A*Form' -and
            $result.Brushes[3].Name -like 'A*K*rnung') 'set order, name, role and second tip'
        Assert-Test ($result.Warnings.Count -eq 1 -and $result.Warnings[0] -like '*Library-Grain.png*') 'bundled grain named in notes'
        foreach ($asset in $result.Brushes) {
            Assert-Test (($asset.Bgra -join ',') -eq ($tip.Bgra -join ',')) 'embedded RGBA values retained'
        }
    }
    $brush = New-Archive 'reference.BRUSH' @{'Brush.archive'=$metadata; 'QuickLook/Thumbnail.png'=$png}
    $result = [BrushViewer.BrushFiles]::Read($brush)
    Assert-Test ([BrushViewer.BrushFiles]::IsSupported($brush) -and $result.Brushes.Count -eq 0) 'thumbnail excluded from pack and batch export'
    $previewPath = $result.GetType().GetField('PreviewPaths','Instance,NonPublic').GetValue($result)[0]
    $read = $app.GetType('BrushViewer.ProcreateReader').GetMethod('ReadPreview',[Reflection.BindingFlags]'Static,NonPublic')
    $preview = $read.Invoke($null, @($brush.PSObject.BaseObject, $previewPath))
    Assert-Test ($preview.PixelWidth -eq 2 -and $preview.PixelHeight -eq 1) 'linked QuickLook preview can be opened'
    Write-Output 'OK: Procreate import, XML and binary set order, separate resources, library references and QuickLook previews.'
} finally {
    foreach ($file in [IO.Directory]::EnumerateFiles($directory)) { [IO.File]::Delete($file) }
    [IO.Directory]::Delete($directory)
}
