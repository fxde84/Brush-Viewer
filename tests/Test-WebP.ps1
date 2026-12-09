param(
    [string] $AssemblyPath = (Join-Path (Split-Path -Parent $PSScriptRoot) 'dist\FX Brush Viewer.exe')
)

$ErrorActionPreference = 'Stop'
$null = [Reflection.Assembly]::LoadFrom($AssemblyPath)
$decoder = (Get-Command ffmpeg.exe -CommandType Application -ErrorAction Stop).Source
$directory = Join-Path ([IO.Path]::GetTempPath()) ('BrushViewer-WebP-' + [Guid]::NewGuid().ToString('N'))
$null = [IO.Directory]::CreateDirectory($directory)
$webp = Join-Path $directory 'brush.webp'
$raw = Join-Path $directory 'decoded.bgra'
$random = [Random]::new(1492)
$sha = [Security.Cryptography.SHA256]::Create()

function Verify-Image([int]$width, [int]$height, [byte[]]$data, [bool]$color) {
    $tip = [BrushViewer.BrushTip]::new()
    $tip.Width = $width
    $tip.Height = $height
    if ($color) {
        $tip.Bgra = $data
        $expected = $data
    } else {
        $tip.Alpha = $data
        $expected = [byte[]]::new(4 * $data.Length)
        for ($i = 0; $i -lt $data.Length; $i++) { $expected[4 * $i + 3] = $data[$i] }
    }

    $stream = [IO.File]::Create($webp)
    try { [BrushViewer.LosslessWebP]::Write($stream, $tip) } finally { $stream.Dispose() }
    $file = [IO.File]::ReadAllBytes($webp)
    if ([Text.Encoding]::ASCII.GetString($file, 8, 8) -ne 'WEBPVP8L') { throw 'Expected lossless VP8L.' }
    if ([BitConverter]::ToUInt32($file, 4) + 8 -ne $file.Length) { throw 'Invalid RIFF length.' }
    $chunk = [BitConverter]::ToUInt32($file, 16)
    if ($chunk + ($chunk % 2) + 20 -ne $file.Length) { throw 'Invalid VP8L payload length.' }
    $dimensions = [BitConverter]::ToUInt32($file, 21)
    if ((($dimensions -band 16383) + 1) -ne $width -or ((($dimensions -shr 14) -band 16383) + 1) -ne $height) { throw 'Invalid dimensions.' }
    & $decoder -hide_banner -loglevel error -y -i $webp -frames:v 1 -c:v rawvideo -pix_fmt bgra -f rawvideo $raw
    if ($LASTEXITCODE -ne 0) { throw 'Independent decoder failed.' }
    $decoded = [IO.File]::ReadAllBytes($raw)
    if ([BitConverter]::ToString($sha.ComputeHash($expected)) -ne [BitConverter]::ToString($sha.ComputeHash($decoded))) {
        throw "Decoded BGRA differs from source ($width x $height)."
    }
}

try {
    Verify-Image 1 1 ([byte[]]@(173, 49, 255, 0)) $true
    Verify-Image 3 2 ([byte[]]@(0, 100, 255, 255, 99, 2)) $false
    # Long flat runs cross both row boundaries and the largest VP8L copy length.
    Verify-Image 16384 2 ([byte[]]::new(32768)) $false
    if ((Get-Item -LiteralPath $webp).Length -gt 300) { throw 'Flat brush data was not compressed.' }
    $color = [byte[]]::new(129 * 65 * 4)
    $random.NextBytes($color)
    Verify-Image 129 65 $color $true
    $gray = [byte[]]::new(307 * 53)
    $random.NextBytes($gray)
    Verify-Image 307 53 $gray $false
    # Strongly skewed histogram and transparent pixels with varying nonzero RGB.
    for ($i = 0; $i -lt $color.Length; $i++) {
        if ($i % 79 -eq 0) { $color[$i] = $random.Next(256) } else { $color[$i] = 0 }
    }
    Verify-Image 129 65 $color $true
    Write-Output 'OK: independent VP8L decode, exact BGRA and alpha, 1..16,384 px, transparent RGB, flat runs and noisy data.'
} finally {
    $sha.Dispose()
    [IO.File]::Delete($webp)
    [IO.File]::Delete($raw)
    [IO.Directory]::Delete($directory)
}
