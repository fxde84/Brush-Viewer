# Recreates the Atelier application icon. Run with Windows PowerShell in STA mode.
param([string] $OutputPath = (Join-Path $PSScriptRoot '..\assets\BrushViewer.ico'))

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName WindowsBase, PresentationCore, PresentationFramework

function New-IconBrush([string] $Hex) {
    [Windows.Media.SolidColorBrush]::new([Windows.Media.ColorConverter]::ConvertFromString($Hex))
}

$tile = New-IconBrush '#8E3D30'
$bristles = New-IconBrush '#F5AF93'
$ferrule = New-IconBrush '#F1D2B6'
$handle = New-IconBrush '#FFF6E8'
$head = [Windows.Media.Geometry]::Parse('M30,20 L67.6,15.7 Q73,15.1 73,20.6 V40.2 Q73,44 69.4,44 H30.6 Q27,44 27,40.3 V24.5 Q27,20.8 30,20 Z')
$grip = [Windows.Media.Geometry]::Parse('M29,48 H71 L68.6,55.2 Q66.8,59.8 59.4,61.7 C55.3,62.8 54.5,66 55.7,71.2 Q58,81.7 55.4,87.4 C53.7,91.3 48.6,91.7 46,88.5 Q42.8,84.9 44.2,73.6 C45,66.4 45.1,63.5 41.4,62.2 Q33.4,60 31.6,55.2 Z')
$band = [Windows.Media.Geometry]::Parse('M29,48 H71 L68.6,55.2 Q67.1,58.4 63.8,60 Q50,58.6 36.6,60.1 Q32.8,58.2 31.6,55.2 Z')
$grooves = [Windows.Media.Geometry]::Parse('M38.8,18 L43.8,17.1 Q43.3,24.5 45.3,33.6 Q40.3,27.8 38.8,18 Z M55.4,16.3 L60.3,15.5 Q59.8,22 61,29.3 Q56.8,24.6 55.4,16.3 Z')

function Render-Icon([int] $Size) {
    $visual = [Windows.Media.DrawingVisual]::new()
    $drawing = $visual.RenderOpen()
    try {
        $drawing.PushTransform([Windows.Media.ScaleTransform]::new($Size / 100, $Size / 100))
        $drawing.DrawRoundedRectangle($tile, $null, [Windows.Rect]::new(1, 1, 98, 98), 21, 21)
        $drawing.PushTransform([Windows.Media.RotateTransform]::new(-22, 50, 50))
        $drawing.DrawGeometry($bristles, $null, $head)
        $drawing.DrawGeometry($handle, $null, $grip)
        if ($Size -ge 32) {
            $drawing.DrawGeometry($ferrule, $null, $band)
            $drawing.DrawGeometry($tile, $null, $grooves)
        }
        $drawing.Pop()
        $drawing.Pop()
    } finally { $drawing.Close() }

    $raster = [Windows.Media.Imaging.RenderTargetBitmap]::new($Size, $Size, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
    $raster.Render($visual)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($raster))
    $buffer = [IO.MemoryStream]::new()
    try {
        $encoder.Save($buffer)
        return ,$buffer.ToArray()
    } finally { $buffer.Dispose() }
}

$frames = foreach ($size in 16, 24, 32, 48, 64, 256) {
    @{ Size = $size; Png = Render-Icon $size }
}

$writer = [IO.BinaryWriter]::new([IO.File]::Create($OutputPath))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$frames.Count)
    $offset = 6 + 16 * $frames.Count
    foreach ($frame in $frames) {
        $writer.Write([byte]($frame.Size % 256))
        $writer.Write([byte]($frame.Size % 256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$frame.Png.Length)
        $writer.Write([uint32]$offset)
        $offset += $frame.Png.Length
    }
    foreach ($frame in $frames) { $writer.Write([byte[]]$frame.Png) }
} finally { $writer.Dispose() }
