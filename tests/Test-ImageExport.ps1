$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing,PresentationCore
$project = Split-Path -Parent $PSScriptRoot
$null = [Reflection.Assembly]::LoadFrom((Join-Path $project 'dist\FX Brush Viewer.exe'))
$directory = Join-Path ([IO.Path]::GetTempPath()) ('BrushViewer-ExportTest-' + [Guid]::NewGuid().ToString('N'))
$null = [IO.Directory]::CreateDirectory($directory)
$written = [Collections.Generic.List[string]]::new()
$bitmapFormats = @('Png', 'Jpeg', 'Bmp', 'Tiff')

function Test-StrokeComparison {
    $render = [BrushViewer.StrokePreview].GetMethod('RenderComparison', [Reflection.BindingFlags]'Static,NonPublic')
    $stamp = [BrushViewer.BrushTip]::new()
    $stamp.Width = 2
    $stamp.Height = 8
    $stamp.Bgra = [byte[]](@(80, 120, 240, 255) * 16)
    $start = [Windows.Point]::new(40, 40)
    $end = [Windows.Point]::new(64, 40)
    $direct = [Windows.Point[]]@($start, $end)
    $split = [Windows.Point[]]@($start, $start, [Windows.Point]::new(43, 40), $end)
    $token = [Threading.CancellationToken]::None
    $line = $render.Invoke($null, @($stamp, $direct, 100, 50, $token))
    $segmented = $render.Invoke($null, @($stamp, $split, 100, 50, $token))
    $stride = $line.PixelWidth * 4
    $row = [Windows.Int32Rect]::new(0, 40, $line.PixelWidth, 1)
    $pixels = [byte[]]::new($stride)
    $other = [byte[]]::new($stride)
    $line.CopyPixels($row, $pixels, $stride, 0)
    $segmented.CopyPixels($row, $other, $stride, 0)
    if ([Convert]::ToBase64String($pixels) -cne [Convert]::ToBase64String($other)) {
        throw 'Dab positions changed when the same path had more input points.'
    }
    foreach ($x in @(40, 48, 56, 64)) {
        $offset = $x * 4
        if (($pixels[$offset..($offset + 3)] -join ',') -ne '80,120,240,128') { throw 'Incorrect dab color, spacing or opacity.' }
        if ($pixels[($x + 3) * 4 + 3] -ne 0) { throw 'Spaced dabs should be separate.' }
    }
    $mask = [BrushViewer.BrushTip]::new()
    $mask.Width = 8
    $mask.Height = 2
    $mask.Alpha = [byte[]](@(255) * 16)
    $overlap = $render.Invoke($null, @($mask, $direct, 25, 50, $token))
    $overlap.CopyPixels($row, $pixels, $stride, 0)
    if ($pixels[48 * 4 + 3] -ne 128) { throw 'Overlapping dabs exceed the selected stroke opacity.' }
    $dab = $render.Invoke($null, @($mask, [Windows.Point[]]@($start), 100, 100, $token))
    $dab.CopyPixels($row, $pixels, $stride, 0)
    if ($pixels[40 * 4 + 3] -ne 255 -or $pixels[48 * 4 + 3] -ne 0) { throw 'A click should draw a single dab.' }
    Write-Output 'OK: comparison handles color and mask tips, shared spacing, path subdivision, opacity and single dabs.'
}

try {
    Test-StrokeComparison
    # Wide, flat bands allow a loss-tolerant check of JPEG's white matte as well.
    $tip = [BrushViewer.BrushTip]::new()
    $tip.Name = 'Pinsel*test'
    $tip.Width = 96
    $tip.Height = 32
    $levels = @(0, 100, 255)
    $tip.Alpha = [byte[]]::new($tip.Width * $tip.Height)
    for ($y = 0; $y -lt $tip.Height; $y++) {
        for ($x = 0; $x -lt $tip.Width; $x++) {
            $tip.Alpha[$y * $tip.Width + $x] = $levels[[int][Math]::Floor($x / 32)]
        }
    }

    foreach ($format in $bitmapFormats) {
        $file = [BrushViewer.BrushImages]::SaveUnique($tip, $directory, $format)
        $written.Add($file)
        $image = [Drawing.Bitmap]::new($file)
        try {
            if ($image.Width -ne $tip.Width -or $image.Height -ne $tip.Height) { throw "Incorrect dimensions in $format" }
            $expectedFormat = [Drawing.Imaging.ImageFormat]::$format
            if ($expectedFormat.Guid -ne $image.RawFormat.Guid) { throw "Incorrect file encoding for $format" }
            for ($band = 0; $band -lt $levels.Count; $band++) {
                $pixel = $image.GetPixel(16 + $band * 32, 16)
                $mask = $levels[$band]
                if ($format -eq 'Png' -or $format -eq 'Tiff') {
                    if ($pixel.A -ne $mask) { throw "Incorrect alpha in $format" }
                    if ($mask -gt 0 -and ($pixel.R -ne 0 -or $pixel.G -ne 0 -or $pixel.B -ne 0)) { throw "Incorrect ink in $format" }
                } else {
                    if ($pixel.A -ne 255) { throw "Incorrect opacity in $format" }
                    foreach ($channel in @($pixel.R, $pixel.G, $pixel.B)) {
                        if ([Math]::Abs($channel - (255 - $mask)) -gt 2) { throw "Incorrect white matte in $format" }
                    }
                }
            }
        } finally { $image.Dispose() }
        Write-Output "OK: $format encoding, original dimensions and mask values."
    }
    $sameName = [BrushViewer.BrushImages]::SaveUnique($tip, $directory, 'Png')
    $written.Add($sameName)
    if ([IO.Path]::GetFileName($sameName) -ne 'Pinsel_test (2).png') { throw 'Duplicate filename handling failed.' }
    [BrushViewer.BrushImages]::Save($tip, $sameName, 'Png', $true)
    Write-Output 'OK: duplicate names, explicit overwrite and temporary file cleanup.'

    $color = [BrushViewer.BrushTip]::new()
    $color.Name = 'Farbspitze'
    $color.Width = $tip.Width
    $color.Height = $tip.Height
    $color.Bgra = [byte[]]::new($color.Width * $color.Height * 4)
    $bgr = @(51, 153, 204)
    for ($i = 0; $i -lt $tip.Alpha.Length; $i++) {
        [Array]::Copy([byte[]]$bgr, 0, $color.Bgra, $i * 4, 3)
        $color.Bgra[$i * 4 + 3] = $tip.Alpha[$i]
    }

    foreach ($format in $bitmapFormats) {
        $file = [BrushViewer.BrushImages]::SaveUnique($color, $directory, $format)
        $written.Add($file)
        $image = [Drawing.Bitmap]::new($file)
        try {
            for ($band = 0; $band -lt $levels.Count; $band++) {
                $pixel = $image.GetPixel(16 + $band * 32, 16)
                $channels = @($pixel.B, $pixel.G, $pixel.R)
                $alpha = $levels[$band]
                $hasAlpha = $format -eq 'Png' -or $format -eq 'Tiff'
                $expectedAlpha = if ($hasAlpha) { $alpha } else { 255 }
                if ($pixel.A -ne $expectedAlpha) { throw "Incorrect color stamp opacity in $format" }
                if ($hasAlpha -and !$alpha) { continue } # GDI+ can discard hidden RGB when decoding.
                for ($c = 0; $c -lt 3; $c++) {
                    $value = $bgr[$c]
                    if (!$hasAlpha) { $value = [Math]::Round(255 - (255 - $value) * $alpha / 255) }
                    $tolerance = if ($format -eq 'Jpeg') { 2 } else { 0 }
                    if ([Math]::Abs($channels[$c] - $value) -gt $tolerance) {
                        throw "Incorrect color band $band, channel $c in $format (expected $value, got $($channels[$c]))."
                    }
                }
            }
        } finally { $image.Dispose() }
        Write-Output "OK: colored $format with correct opacity and color."
    }

    # A fully transparent green pixel must not introduce a green fringe in previews.
    $edge = [BrushViewer.BrushTip]::new()
    $edge.Name = 'Kante'
    $edge.Width = 2
    $edge.Height = 1
    $edge.Bgra = [byte[]](64, 10, 255, 255, 0, 255, 0, 0)
    $preview = [BrushViewer.BrushImages]::Render($edge, 1, [Windows.Media.Colors]::Black)
    $reduced = [byte[]]::new(4)
    $preview.CopyPixels($reduced, 4, 0)
    if (($reduced -join ',') -ne '64,10,255,128') { throw 'Thumbnail did not use alpha-weighted colors.' }
    $stroke = [BrushViewer.StrokePreview]::Render($edge)
    $pixels = [byte[]]::new($stroke.PixelWidth * $stroke.PixelHeight * 4)
    $stroke.CopyPixels($pixels, $stroke.PixelWidth * 4, 0)
    $found = $false
    for ($i = 0; $i -lt $pixels.Length; $i += 4) {
        if ($pixels[$i + 3] -lt 96) { continue }
        if ($pixels[$i] -ne 64 -or $pixels[$i + 1] -ne 10 -or $pixels[$i + 2] -ne 255) {
            throw 'Stroke simulation introduced color from a transparent pixel.'
        }
        $found = $true
        break
    }
    if (!$found) { throw 'Expected a visible colored brush stroke.' }
    Write-Output 'OK: alpha-weighted thumbnail and colored stroke.'

    foreach ($format in @('Gbr', 'WebP')) {
        $first = [BrushViewer.BrushImages]::SaveUnique($edge, $directory, $format)
        $written.Add($first)
        $duplicate = [BrushViewer.BrushImages]::SaveUnique($edge, $directory, $format)
        $written.Add($duplicate)
        $extension = '.' + $format.ToLowerInvariant()
        if ([IO.Path]::GetFileName($duplicate) -ne ('Kante (2)' + $extension)) { throw "Duplicate $format filename failed." }
        [BrushViewer.BrushImages]::Save($edge, $duplicate, $format, $true)
        $bytes = [IO.File]::ReadAllBytes($duplicate)
        if ($format -eq 'Gbr') {
            if ([Text.Encoding]::ASCII.GetString($bytes, 20, 4) -cne 'GIMP') { throw 'Expected GIMP brush.' }
        } elseif ([Text.Encoding]::ASCII.GetString($bytes, 8, 8) -cne 'WEBPVP8L') {
            throw 'Expected lossless WebP.'
        }
        Write-Output "OK: $format single and collision-safe batch export."
    }
    $numbered = [BrushViewer.BrushImages]::SaveUnique($edge, $directory, 'Gbr', '002 - Kante')
    $written.Add($numbered)
    if ([IO.Path]::GetFileName($numbered) -cne '002 - Kante.gbr' -or
        [BrushViewer.GimpBrushes]::ReadGbr($numbered).Brushes[0].Name -cne $edge.Name) {
        throw 'GIH frame numbering changed the embedded brush name.'
    }
    if ([IO.Directory]::GetFiles($directory).Count -ne $written.Count) { throw 'Unexpected output files.' }
} finally {
    foreach ($file in $written) { [IO.File]::Delete($file) }
    [IO.Directory]::Delete($directory)
}
