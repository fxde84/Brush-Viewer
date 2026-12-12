param([string] $SingleBrush, [string] $DualSet, [string] $LibraryBrush, [string] $AcceptanceSet)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem, PresentationFramework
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

function Click-Button($button) {
    $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent, $button))
}

function Test-NativeView([string] $setFile, [string] $singleFile) {
    $dispatcher = [Windows.Threading.Dispatcher]::CurrentDispatcher
    $previous = [Threading.SynchronizationContext]::Current
    [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($dispatcher))
    $ui = [Windows.Application]::Current
    if (!$ui) { $ui = [Windows.Application]::new() }
    $ui.ShutdownMode = 'OnExplicitShutdown'
    [IO.File]::WriteAllText((Join-Path $directory 'language.txt'), 'de')
    $constructor = [BrushViewer.Workbench].GetConstructor([Reflection.BindingFlags]'NonPublic,Instance', $null, [type[]]@([string]), $null)
    $bench = $constructor.Invoke(@((Join-Path $directory 'appearance.txt').PSObject.BaseObject))
    $window = $bench.Window
    try {
        $window.Show()
        foreach ($file in $setFile,$singleFile) {
            $task = $bench.OpenAsync($file)
            $clock = [Diagnostics.Stopwatch]::StartNew()
            while (!$task.IsCompleted -and $clock.Elapsed.TotalSeconds -lt 30) {
                $dispatcher.Invoke([Windows.Threading.DispatcherPriority]::ApplicationIdle, [Action]{})
                Start-Sleep -Milliseconds 10
            }
            Assert-Test $task.IsCompleted 'opening Procreate sources completed'
            $null = $task.GetAwaiter().GetResult()
        }
        $hostControl = $window.FindName('ProcreateHost')
        $view = $hostControl.Content
        $cards = $view.FindName('Cards')
        $order = $view.FindName('Order')
        Assert-Test ($hostControl.IsVisible -and $cards.Items.Count -eq 3) 'incremental open selects native gallery with one card per brush'
        $dual = $cards.Items[0]; $reference = $cards.Items[2]
        $dual.Marked = $true; $reference.Marked = $true
        $cards.SelectedItem = $dual
        $window.UpdateLayout()
        $dispatcher.Invoke([Windows.Threading.DispatcherPriority]::ApplicationIdle, [Action]{})
        Assert-Test ($view.FindName('ResourcesList').Items.Count -eq 4 -and $dual.Preview -and $reference.Notes -match 'Library-Grain') 'visible dual details and reference-only card'
        $view.FindName('Search').Text = [IO.Path]::GetFileName($singleFile)
        Assert-Test ($cards.Items.Count -eq 1 -and $order.Items.Count -eq 2) "search keeps cross-file marks (cards=$($cards.Items.Count), order=$($order.Items.Count), query=$($view.FindName('Search').Text), source=$($reference.Source))"
        $view.FindName('SetName').Text = 'Meine Auswahl'
        $order.SelectedIndex = 1
        Click-Button $view.FindName('Up')
        Assert-Test ($order.Items[0] -eq $reference -and $view.FindName('Export').IsEnabled) 'set order and export enabled'
        Click-Button $view.FindName('ResourcesView')
        Assert-Test ($window.FindName('LibraryWorkspace').IsVisible -and $window.FindName('AddToPackButton').IsEnabled) 'tip gallery exposes embedded resources for FX workflows'
        Click-Button $window.FindName('AddToPackButton')
        Assert-Test ($window.FindName('PackLabel').Text -eq 'Eigenes Pack (1)') 'embedded resource can enter an FX pack'
        $flags = [Reflection.BindingFlags]'Instance,NonPublic'
        $tips = [BrushViewer.Workbench].GetField('entries',$flags).GetValue($bench)
        $tips[0].Marked = $true; $tips[1].Marked = $true
        Assert-Test ($window.FindName('CompareStrokesButton').IsEnabled) 'two embedded resources enable stroke comparison'
        Click-Button $window.FindName('AddMarksToPackButton')
        $fx = [BrushViewer.Workbench].GetField('pack',$flags).GetValue($bench)
        $items = $fx.GetType().GetField('Items',$flags).GetValue($fx)
        Assert-Test ($items.Count -eq 2) 'two distinct resources collected independently of native selection'
        $shape = $dual.Resources[0].Tip
        $pngFile = Join-Path $directory 'Resource.png'
        [BrushViewer.BrushImages]::Save($shape,$pngFile,'Png',$false)
        $savedTip = [BrushViewer.BrushFiles]::Read($pngFile).Brushes[0]
        Assert-Test ($shape.Width -eq $savedTip.Width -and $shape.Height -eq $savedTip.Height -and
            [Convert]::ToBase64String($shape.Bgra) -ceq [Convert]::ToBase64String($savedTip.Bgra)) 'resource PNG original size and pixels'
        $oraFile = (Join-Path $directory 'Resources.ora').PSObject.BaseObject
        $save = $app.GetType('BrushViewer.BrushPackFiles').GetMethod('Save',[Reflection.BindingFlags]'Static,NonPublic')
        $rasterTips = [BrushViewer.BrushTip[]]@($items | ForEach-Object { $_.GetType().GetProperty('Tip',$flags).GetValue($_) })
        $ora = [Enum]::Parse($app.GetType('BrushViewer.PackFormat'),'Ora')
        $save.Invoke($null,@($rasterTips,'Resources',$oraFile,$ora,[BrushViewer.BrushImageFormat]::Png,0,$false,[Threading.CancellationToken]::None,$null))
        $archive = [IO.Compression.ZipFile]::OpenRead($oraFile)
        try {
            $reader = [IO.StreamReader]::new($archive.GetEntry('stack.xml').Open())
            try { $layers = ([xml]$reader.ReadToEnd()).image.stack.layer } finally { $reader.Dispose() }
            Assert-Test ($layers.Count -eq 2 -and $layers[0].name -ceq $items[0].Name -and $layers[1].name -ceq $items[1].Name) 'OpenRaster keeps named layers for Procreate resources'
        } finally { $archive.Dispose() }
        Click-Button $window.FindName('ProcreateViewButton')
        Assert-Test ($hostControl.IsVisible -and $order.Items[0] -eq $reference) 'returning to native view preserves order'
        Click-Button $view.FindName('Clear')
        Assert-Test ($window.FindName('DropZone').IsVisible -and $cards.Items.Count -eq 0 -and $order.Items.Count -eq 0) 'clearing releases native selection'
    } finally { $window.Close(); [Threading.SynchronizationContext]::SetSynchronizationContext($previous) }
}

function Prepare-Set($brushes, [string] $title) {
    $brushType = $app.GetType('BrushViewer.ProcreateBrush')
    $typed = [Array]::CreateInstance($brushType, $brushes.Count)
    for ($i = 0; $i -lt $typed.Length; $i++) { $typed.SetValue($brushes[$i], $i) }
    $prepare = $app.GetType('BrushViewer.ProcreateSet').GetMethod('Prepare', [Reflection.BindingFlags]'Static,NonPublic')
    return $prepare.Invoke($null, @($typed, $title.PSObject.BaseObject))
}

function Read-MemberHashes([string] $path, [string] $prefix) {
    $members = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    $archive = [IO.Compression.ZipFile]::OpenRead($path)
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        foreach ($member in $archive.Entries) {
            if (!$member.FullName.StartsWith($prefix, [StringComparison]::Ordinal)) { continue }
            $key = $member.FullName.Substring($prefix.Length)
            if (!$key) { continue }
            $stream = $member.Open()
            try { $members.Add($key, [Convert]::ToBase64String($sha.ComputeHash($stream))) }
            finally { $stream.Dispose() }
        }
    } finally { $sha.Dispose(); $archive.Dispose() }
    return ,$members
}

function Test-RoundTrip($brushes, [string] $title, [string] $outPath) {
    $prepared = Prepare-Set $brushes $title
    try { [IO.File]::Copy($prepared, $outPath) } finally { [IO.File]::Delete($prepared) }
    $opened = [BrushViewer.BrushFiles]::Read($outPath)
    Assert-Test ($opened.SetName -ceq $title -and $opened.Presets.Count -eq $brushes.Count) 'set name and brush count'
    $ids = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    for ($i = 0; $i -lt $brushes.Count; $i++) {
        $before = $brushes[$i]; $after = $opened.Presets[$i]
        $prefix = $before.GetType().GetField('Prefix', 'Instance,NonPublic')
        $targetPrefix = $prefix.GetValue($after)
        Assert-Test ($ids.Add($targetPrefix) -and $after.Name -ceq $before.Name) 'distinct folder IDs with original names in order'
        Assert-Test (($null -eq $before.Preview) -eq ($null -eq $after.Preview) -and $after.Resources.Count -eq $before.Resources.Count) 'preview and dual resources restored'
        $original = Read-MemberHashes $before.SourcePath ($prefix.GetValue($before))
        $export = Read-MemberHashes $outPath $targetPrefix
        Assert-Test ($original.Count -eq $export.Count) 'all original members retained'
        foreach ($key in $original.Keys) {
            Assert-Test ($export.ContainsKey($key) -and $export[$key] -ceq $original[$key]) "original bytes for $key"
        }
    }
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
    # Reuse the same folder ID and display name from two different source sets.
    $entries['B/Sub01/Brush.archive'] = $metadata
    $entries['B/Engine/opaque.bin'] = [byte[]]@(1,7,9,13)
    $firstPath = New-Archive 'First.brushset' $entries
    $entries['B/Engine/opaque.bin'] = [byte[]]@(5,6,7)
    $secondPath = New-Archive 'Second.brushset' $entries
    $first = [BrushViewer.BrushFiles]::Read($firstPath)
    $second = [BrushViewer.BrushFiles]::Read($secondPath)
    Assert-Test ($first.Presets.Count -eq 2 -and $first.Presets[0].Resources.Count -eq 4) 'one card per brush with both tips'
    Assert-Test ($result.Presets.Count -eq 1 -and $result.Presets[0].Notes -like '*Library-Grain.png*') 'reference-only card'
    Test-NativeView $firstPath $brush
    # Each complete Procreate preset is one searchable result, even without an embedded tip.
    $instance = [Reflection.BindingFlags]'Instance,NonPublic'
    $sourceType = $app.GetType('BrushViewer.CatalogSource')
    foreach ($filePath in $firstPath,$brush,$pngPath) {
        $inputStream = [IO.File]::OpenRead($filePath)
        try {
            $source = $sourceType.GetMethod('Read',[Reflection.BindingFlags]'Static,NonPublic').Invoke(
                $null,@($filePath.PSObject.BaseObject,$inputStream))
        } finally { $inputStream.Dispose() }
        $indexed = $sourceType.GetField('Brushes',$instance).GetValue($source)
        if ($filePath -eq $firstPath) {
            Assert-Test ($indexed.Count -eq 2 -and $indexed[0].Name -eq 'Welle') 'catalog groups dual brush resources'
        } elseif ($filePath -eq $brush) {
            Assert-Test ($indexed.Count -eq 1 -and $indexed[0].Name -eq 'Welle') 'catalog lists reference-only brush'
        } else {
            Assert-Test ($indexed.Count -eq 1 -and $indexed[0].Name -eq 'pixels') 'catalog lists PNG by filename'
        }
    }
    $chosen = @($second.Presets[0], $result.Presets[0], $first.Presets[0])
    Test-RoundTrip $chosen 'FX <A & B>' (Join-Path $directory 'Roundtrip.brushset')

    # Alter just the advertised checksum of an opaque engine file.
    $damaged = Join-Path $directory 'Checksum.brushset'
    $raw = [IO.File]::ReadAllBytes($firstPath)
    $memberName = 'B/Engine/opaque.bin'
    $position = [Text.Encoding]::ASCII.GetString($raw).LastIndexOf($memberName, [StringComparison]::Ordinal) - 46
    Assert-Test ([BitConverter]::ToUInt32($raw,$position) -eq 0x02014b50) 'fixture central directory entry'
    $raw[$position + 16] = $raw[$position + 16] -bxor 8
    [IO.File]::WriteAllBytes($damaged,$raw)
    $broken = [BrushViewer.BrushFiles]::Read($damaged)
    $reason = ''
    try { Prepare-Set @($broken.Presets[0]) 'Broken' } catch { $reason = $_.Exception.GetBaseException().Message }
    Assert-Test ($reason -like '*Welle (Checksum.brushset)*Engine/opaque.bin*') 'unreadable original member named before saving'

    $reason = ''
    try { Prepare-Set @($first.Presets[1]) 'Invalid' } catch { $reason = $_.Exception.GetBaseException().Message }
    Assert-Test ($reason -like '*A (First.brushset)*Brush.archive*') 'named preflight error before save'
    [IO.File]::AppendAllText($secondPath, 'changed')
    $reason = ''
    try { Prepare-Set $chosen 'Changed' } catch { $reason = $_.Exception.GetBaseException().Message }
    Assert-Test ($reason -like '*Welle (Second.brushset)*') 'changed source cannot silently replace the selected original'

    if ($DualSet -or $SingleBrush -or $LibraryBrush) {
        $dualLibrary = [BrushViewer.BrushFiles]::Read($DualSet)
        $dual = @($dualLibrary.Presets | Where-Object { $_.Resources.Count -eq 4 })[0]
        $solo = [BrushViewer.BrushFiles]::Read($SingleBrush).Presets[0]
        $reference = [BrushViewer.BrushFiles]::Read($LibraryBrush).Presets[0]
        Assert-Test ($dual -and $solo -and $reference -and !@($reference.Resources | Where-Object Embedded).Count) 'original dual, single and library-only brushes'
        $path = Join-Path $directory 'FX Atelier.brushset'
        Test-RoundTrip @($dual,$reference,$solo) 'FX Atelier' $path
        if ($AcceptanceSet) { [IO.File]::Copy($path, $AcceptanceSet) }
        Write-Output ("OK: original brushes in order: {0}, {1}, {2}." -f $dual.Name,$reference.Name,$solo.Name)
    }
    Write-Output 'OK: native set round trip, all member hashes, duplicate names and folder IDs, references and preflight errors.'
    Write-Output 'OK: Procreate import, XML and binary set order, separate resources, library references and QuickLook previews.'
} finally {
    foreach ($file in [IO.Directory]::EnumerateFiles($directory)) { [IO.File]::Delete($file) }
    [IO.Directory]::Delete($directory)
}
