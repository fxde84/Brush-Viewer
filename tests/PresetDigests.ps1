function Add-PresetDigests($lib, $digests, $sha, $directory) {
    $png = Join-Path $directory 'local.png'
    foreach ($tip in $lib.Brushes) {
        [BrushViewer.BrushImages]::Save($tip,$png,'Png',$true)
        $decoded = [BrushViewer.BrushFiles]::Read($png).Brushes[0]
        $pixels = [IO.MemoryStream]::new()
        try {
            $pixels.Write([BitConverter]::GetBytes([int]$decoded.Width),0,4)
            $pixels.Write([BitConverter]::GetBytes([int]$decoded.Height),0,4)
            $pixels.Write($decoded.Bgra,0,$decoded.Bgra.Length)
            $pixels.Position = 0
            $digests.Write($sha.ComputeHash($pixels),0,32)
        } finally { $pixels.Dispose() }
    }
}
