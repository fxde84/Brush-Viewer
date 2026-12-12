param([Parameter(Position = 0, ValueFromRemainingArguments = $true)][string[]] $ReferenceFile = @())

$ErrorActionPreference = 'Stop'
$src = Join-Path (Split-Path -Parent $PSScriptRoot) 'src'
Add-Type -Path @('BrushLibrary.cs', 'GimpBrushes.cs', 'AppText.cs', 'AppText.Catalog.cs' | ForEach-Object { Join-Path $src $_ })

function HexBytes([string] $hex) {
    $digits = $hex -replace '\s', ''
    $values = [byte[]]::new($digits.Length / 2)
    for ($i = 0; $i -lt $values.Length; $i++) {
        $values[$i] = [Convert]::ToByte($digits.Substring(2 * $i, 2), 16)
    }
    return ,$values
}

function Assert-Test([bool] $ok, [string] $message) {
    if (-not $ok) { throw $message }
}

function Assert-Bytes([byte[]] $actual, [byte[]] $expected, [string] $message) {
    Assert-Test ([Convert]::ToBase64String($actual) -ceq [Convert]::ToBase64String($expected)) $message
}

function Save-Bytes($tip) {
    $output = [IO.MemoryStream]::new()
    try {
        [BrushViewer.GimpBrushes]::WriteGbr($output, $tip)
        return ,$output.ToArray()
    } finally { $output.Dispose() }
}

function Assert-Rejected([scriptblock] $action) {
    try { $null = & $action } catch {
        if ($_.Exception.GetBaseException() -is [IO.InvalidDataException]) { return }
        throw
    }
    throw 'Expected an InvalidDataException.'
}

$directory = Join-Path ([IO.Path]::GetTempPath()) ('BrushViewer-GimpTests-' + [Guid]::NewGuid().ToString('N'))
$gbr = Join-Path $directory 'Mask.gbr'
$gih = Join-Path $directory 'Pipe.gih'
$null = [IO.Directory]::CreateDirectory($directory)
try {
    # Independent byte-level vectors with straight RGBA (including color at alpha zero).
    $gray = HexBytes '00000022 00000002 00000003 00000001 00000001 47494d50 00000036 4772c3bc6e00 0064ff'
    $color = HexBytes '00000020 00000002 00000002 00000001 00000004 47494d50 00000019 526f7400 ff001480 01020300'
    [IO.File]::WriteAllBytes($gbr, $gray)
    $tip = [BrushViewer.GimpBrushes]::ReadGbr($gbr).Brushes[0]
    Assert-Test ($tip.Width -eq 3 -and $tip.Height -eq 1 -and $tip.Name -ceq ('Gr' + [char]0xfc + 'n') -and $tip.Spacing -eq 54) 'GBR name, size or spacing'
    Assert-Bytes $tip.Alpha (HexBytes '0064ff') 'GBR grayscale polarity'
    Assert-Bytes (Save-Bytes $tip) $gray 'GBR mask export differs from the original'
    [IO.File]::WriteAllBytes($gbr, $color)
    $tip = [BrushViewer.GimpBrushes]::ReadGbr($gbr).Brushes[0]
    Assert-Bytes $tip.Bgra (HexBytes '1400ff80 03020100') 'GBR RGBA channel order or transparent RGB'
    Assert-Bytes (Save-Bytes $tip) $color 'GBR RGBA export differs from the original'

    $v1 = HexBytes '00000019 00000001 00000001 00000001 00000001 4772fc6e00 9a'
    [IO.File]::WriteAllBytes($gbr, $v1)
    $tip = [BrushViewer.GimpBrushes]::ReadGbr($gbr).Brushes[0]
    Assert-Test ($tip.Spacing -eq 25 -and $tip.Name -ceq ('Gr' + [char]0xfc + 'n') -and $tip.Alpha[0] -eq 154) 'GBR v1 metadata and mask'
    $v3 = HexBytes '0000001d 00000003 00000003 00000001 00000012 47494d50 0000000a 00 0000 3f00 3f80'
    [IO.File]::WriteAllBytes($gbr, $v3)
    $tip = [BrushViewer.GimpBrushes]::ReadGbr($gbr).Brushes[0]
    Assert-Bytes $tip.Alpha (HexBytes '0080ff') 'CinePaint mask'
    Assert-Test ($tip.Name -ceq 'Mask') 'GBR empty name fallback'

    $pipeHeader = [Text.Encoding]::ASCII.GetBytes("Tinte`r`n4 ncells:4 dim:1 rank0:4 sel0:random`r`n")
    [IO.File]::WriteAllBytes($gih, [byte[]]($pipeHeader + $color + $gray + $color + $v3))
    $pipe = [BrushViewer.GimpBrushes]::ReadGih($gih)
    Assert-Test ($pipe.Warnings.Count -eq 0 -and $pipe.Brushes.Count -eq 4) 'GIH frame count'
    Assert-Test ($pipe.Brushes[0].Name -ceq $pipe.Brushes[2].Name -and $pipe.Brushes[3].Name -ceq 'Tinte 4') 'GIH duplicate names and empty frame name'
    Assert-Bytes (Save-Bytes $pipe.Brushes[0]) $color 'GIH first frame'
    Assert-Bytes (Save-Bytes $pipe.Brushes[1]) $gray 'GIH second frame'
    Assert-Bytes (Save-Bytes $pipe.Brushes[2]) $color 'GIH third frame'
    Assert-Bytes $pipe.Brushes[3].Alpha (HexBytes '0080ff') 'GIH last frame'

    [IO.File]::WriteAllBytes($gih, [byte[]]($pipeHeader + $color + (HexBytes '00000022')))
    $partial = [BrushViewer.GimpBrushes]::ReadGih($gih)
    Assert-Test ($partial.Brushes.Count -eq 1 -and $partial.Warnings.Count -eq 1) 'GIH partial recovery'
    [IO.File]::WriteAllBytes($gih, [Text.Encoding]::ASCII.GetBytes("X`n400000000`n"))
    Assert-Rejected { [BrushViewer.GimpBrushes]::ReadGih($gih) }
    [IO.File]::WriteAllBytes($gih, [byte[]]::new(8192))
    Assert-Rejected { [BrushViewer.GimpBrushes]::ReadGih($gih) }
    foreach ($field in @(0,4,8,12,16,20,24)) {
        $bad = $gray.Clone()
        $bad[$field] = 255
        [IO.File]::WriteAllBytes($gbr, $bad)
        Assert-Rejected { [BrushViewer.GimpBrushes]::ReadGbr($gbr) }
    }
    [IO.File]::WriteAllBytes($gbr, $color[0..($color.Length - 2)])
    Assert-Rejected { [BrushViewer.GimpBrushes]::ReadGbr($gbr) }
    $tip.Name = ('a' * 253) + [char]0x20ac
    $encoded = Save-Bytes $tip
    [IO.File]::WriteAllBytes($gbr, $encoded)
    Assert-Test ([BrushViewer.GimpBrushes]::ReadGbr($gbr).Brushes[0].Name -ceq ('a' * 253)) 'UTF-8 length boundary'
    Write-Output 'OK: GBR v1/v2/v3 import, binary round trips, color/alpha, GIH frame order, recovery and invalid headers.'

    # Optional: compare canonical v2 reference files from GIMP's distributed brush collection.
    foreach ($path in $ReferenceFile) {
        $resolved = (Resolve-Path -LiteralPath $path).ProviderPath
        $original = [IO.File]::ReadAllBytes($resolved)
        if ([IO.Path]::GetExtension($resolved) -eq '.gbr') {
            $brushes = [BrushViewer.GimpBrushes]::ReadGbr($resolved)
            $offset = 0
        } else {
            $brushes = [BrushViewer.GimpBrushes]::ReadGih($resolved)
            $first = [Array]::IndexOf($original, [byte]10)
            $offset = [Array]::IndexOf($original, [byte]10, $first + 1) + 1
        }
        Assert-Test ($brushes.Warnings.Count -eq 0) 'Reference import warnings'
        foreach ($brush in $brushes.Brushes) {
            $encoded = Save-Bytes $brush
            $expected = [byte[]]::new($encoded.Length)
            [Array]::Copy($original, $offset, $expected, 0, $expected.Length)
            Assert-Bytes $encoded $expected 'Extracted GBR differs from the reference file'
            $offset += $encoded.Length
        }
        Assert-Test ($offset -eq $original.Length) 'Reference payload length'
        Write-Output "OK: $([IO.Path]::GetFileName($path)), $($brushes.Brushes.Count) byte-identical GBR record(s)."
    }
} finally {
    [IO.File]::Delete($gbr)
    [IO.File]::Delete($gih)
    [IO.Directory]::Delete($directory)
}
