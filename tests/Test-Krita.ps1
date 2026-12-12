param([string] $SampleFolder)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem, PresentationFramework
$project = Split-Path -Parent $PSScriptRoot
$app = [Reflection.Assembly]::LoadFrom((Join-Path $project 'dist\FX Brush Viewer.exe'))
$directory = Join-Path ([IO.Path]::GetTempPath()) ('FX-Krita-' + [guid]::NewGuid().ToString('N'))
$folder = [IO.Directory]::CreateDirectory((Join-Path $directory 'nested')).FullName
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$static = [Reflection.BindingFlags]'Static,NonPublic'
$dispatcher = [Windows.Threading.Dispatcher]::CurrentDispatcher
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($dispatcher))
$ui = [Windows.Application]::new()
$ui.ShutdownMode = 'OnExplicitShutdown'

function Assert-Krita([bool] $ok, [string] $message) {
    if (!$ok) { throw $message }
}

function Wait-Krita([scriptblock] $condition) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do {
        $dispatcher.Invoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,[Action]{})
        if (& $condition) { return }
        Start-Sleep -Milliseconds 10
    } while ($clock.Elapsed.TotalSeconds -lt 20)
    throw 'Timed out waiting for the Krita view'
}

function Invoke-KritaButton($button) {
    $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent,$button))
}

. (Join-Path $PSScriptRoot 'PresetDigests.ps1')

function Test-KritaOriginals {
    # SHA-256 over image digests, in manifest order. See docs/krita-format-check.md.
    $cases = @(
        @('b)_Basic-5_Size_default.kpp',1,0,'e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855'),
        @('j)_WaterC_Basic_Lines-Dry.kpp',1,1,'b4c4a1dd03aae66ede5cead353bb59ff0d3a21a2b977c72a0daecd18b9eba429'),
        @('j)_WaterC_Basic_Lines-Wet-Pattern.kpp',1,1,'663412986b3f018a4414854ec01795dc4b9dc1addc48c3e6028affc5ec24b53c'),
        @('Krita_3_Default_Resources.bundle',131,128,'f7e8a7132d1277cbc40ac515290fd82b3c7cfaf17b0c3606176ee53baa292b55'),
        @('Krita_4_Default_Resources.bundle',117,215,'e7c6d7ba0b1821cc76bfb94e1299b405e54806a2b8fd6d1d7a4995cc31f06869'),
        @('RGBA_brushes.bundle',6,19,'c621bea8a951c59dab0673a6858788da9987d33683fa4b264a9b58f5193c1fc1'),
        @('preset-stripes-vert-v2.kpp',1,1,'dc7f02d778012e2c3fbb883a1c4fa0f73748ea12ae2e2a159f6ec0536c58cb88'),
        @('test-embedded-resources-2.2.kpp',1,1,'115e2f20cac28852e8cf9f31973e45bac4b8ede5d703f537efeb73dec4af8f3d'),
        @('test-embedded-resources-5.0.kpp',1,2,'11c2d9185611be05a4a15237ff682625786ece4f7627f4e80377f0ce308941c5'),
        @('test-embedded-resources-bad-md5.kpp',1,2,'fda2ed1c5da9331f3879d7291d358fe9afcba8e16d391d456be71870cef95d20')
    )
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        foreach ($case in $cases) {
            $name = $case[0]
            $source = (Resolve-Path -LiteralPath (Join-Path $SampleFolder $name)).ProviderPath
            $lib = [BrushViewer.BrushFiles]::Read($source)
            Assert-Krita ($lib.Presets.Count -eq $case[1] -and $lib.Brushes.Count -eq $case[2]) "$name counts"
            Assert-Krita (!@($lib.Presets | Where-Object { !$_.Preview }).Count) "$name thumbnails"
            $digests = [IO.MemoryStream]::new()
            try {
                Add-PresetDigests $lib $digests $sha $directory
                $digests.Position = 0
                $digest = [BitConverter]::ToString($sha.ComputeHash($digests)).Replace('-','')
                Assert-Krita ($digest -eq $case[3]) "$name dimensions and BGRA ($digest)"
            } finally { $digests.Dispose() }
        }
    } finally { $sha.Dispose() }
    Write-Output 'OK: 261 Krita presets with previews and 370 original PNG exports matched independent reference data.'
}

function Test-KritaCatalog {
    $type = $app.GetType('BrushViewer.BrushCatalog')
    $file = (Join-Path $directory 'library.json').PSObject.BaseObject
    $errors = [Collections.Generic.List[string]]::new()
    foreach ($stage in 'save','reopen','moved') {
        if ($stage -eq 'moved') { [IO.File]::Move($bundle,(Join-Path $folder 'renamed.bundle')) }
        $catalog = $type.GetMethod('Read',$static).Invoke($null,@($file))
        if ($stage -eq 'save') { $type.GetField('Folders',$flags).GetValue($catalog).Add($folder) }
        $null = $type.GetMethod('Refresh',$flags).Invoke($catalog,@($true,$errors,[Threading.CancellationToken]::None))
        $sources = $type.GetField('Sources',$flags).GetValue($catalog)
        $items = @($sources | ForEach-Object { $_.GetType().GetField('Brushes',$flags).GetValue($_) })
        Assert-Krita ($items.Count -eq 11 -and !$errors.Count) 'catalog indexes each KPP including missing presets'
        $entry = $items | Where-Object Name -eq 'Second'
        if ($stage -eq 'save') {
            $entry.Favorite = $true
            $entry.Tags = 'Watercolor'
            $type.GetMethod('Save',$flags).Invoke($catalog,@($file))
        } else {
            Assert-Krita ($entry.Available -and $entry.GetType().GetMethod('Matches',$flags).Invoke($entry,@('water',$true))) 'persistent metadata'
            $first = $items | Where-Object Name -eq 'First'
            Assert-Krita (!$first.Favorite -and !$first.Tags) 'same tip, independent favorites and tags'
            $preview = $app.GetType('BrushViewer.CatalogWindow').GetMethod('Preview',$static).Invoke($null,@($entry.PSObject.BaseObject))
            Assert-Krita ($preview.PixelWidth -eq 1) 'catalog shows thumbnail rather than tip'
        }
    }
    $task = $bench.GetType().GetMethod('OpenCatalogBrush',$flags).Invoke($bench,@($entry.PSObject.BaseObject))
    Wait-Krita { $task.IsCompleted }
    $task.GetAwaiter().GetResult() | Out-Null
    Assert-Krita ($cards.SelectedItem.Source -like 'renamed.bundle*two.kpp' -and $cards.SelectedItem.Name -eq 'Second') 'open moved bundle at preset'
}

try {
    $bundle = Join-Path $folder 'test.BUNDLE'
    $single = Join-Path $folder 'solo.KPP'
    [IO.File]::Copy((Join-Path $PSScriptRoot 'sample.bundle'),$bundle)
    [IO.File]::Copy((Join-Path $PSScriptRoot 'single.kpp'),$single)
    $lib = [BrushViewer.BrushFiles]::Read($bundle)
    Assert-Krita ($lib.Presets.Count -eq 10 -and $lib.Brushes.Count -eq 4) 'manifest order, duplicate names, missing and corrupt data'
    Assert-Krita ($lib.Presets[0].Name -eq 'First' -and $lib.Presets[1].Name -eq 'Second') 'shared tip'
    Assert-Krita ($lib.Presets[2].Preview -and !$lib.Presets[2].Resources[0].Embedded) 'unlisted brush is not a match'
    Assert-Krita (!$lib.Presets[3].Resources[0].Embedded -and !$lib.Presets[5].Resources[0].Embedded) 'ambiguous path and bad checksum'
    Assert-Krita (!$lib.Presets[4].Preview -and !$lib.Presets[9].Preview -and $lib.Warnings.Count -eq 7) 'broken and missing KPP'
    Assert-Krita ($lib.Brushes[1].Width -eq 3 -and $lib.Brushes[0].Width -eq 2) 'texture and brush are separate'
    Assert-Krita ($lib.Presets[6].Resources[0].Embedded -and $lib.Brushes[3].Width -eq 3) 'explicit subfolder wins'
    Assert-Krita (!$lib.Presets[7].Resources[0].Embedded -and !$lib.Presets[8].Resources[0].Embedded) 'unsafe path and disguised preview'
    $original = [BrushViewer.BrushFiles]::Read($single)
    Assert-Krita ($original.Presets[0].Preview.PixelWidth -eq 1 -and $original.Brushes.Count -eq 1) 'single preset preview'
    $png = Join-Path $directory 'saved.png'
    [BrushViewer.BrushImages]::Save($original.Brushes[0],$png,'Png',$false)
    $saved = [BrushViewer.BrushFiles]::Read($png).Brushes[0]
    Assert-Krita (($saved.Bgra -join ',') -eq '90,40,1,127,7,8,9,0') 'exact color and transparent RGB'
    foreach ($invalid in 'preview.kpp','bad.kpp','bad.bundle') {
        $path = Join-Path $directory $invalid
        if ($invalid -eq 'preview.kpp') { [IO.File]::Copy($png,$path) }
        else { [IO.File]::WriteAllBytes($path,[IO.File]::ReadAllBytes($single)[0..60]) }
        $failed = $false
        try { [void][BrushViewer.BrushFiles]::Read($path) } catch [IO.InvalidDataException] { $failed = $true }
        Assert-Krita $failed $invalid
    }
    [IO.File]::WriteAllText((Join-Path $directory 'language.txt'), 'de')
    $constructor = [BrushViewer.Workbench].GetConstructor($flags,$null,[type[]]@([string]),$null)
    $bench = $constructor.Invoke(@((Join-Path $directory 'appearance.txt').PSObject.BaseObject))
    $window = $bench.Window
    $window.Show()
    $view = $window.FindName('ProcreateHost').Content
    $cards = $view.FindName('Cards')
    $zone = $window.FindName('DropZone')
    $data = [Windows.DataObject]::new()
    $data.SetData([Windows.DataFormats]::FileDrop, [string[]]@($single,$bundle))
    $constructor = [Windows.DragEventArgs].GetConstructors($flags) | Where-Object { $_.GetParameters().Length -eq 5 }
    $drag = $constructor.Invoke([object[]]@($data,[Windows.DragDropKeyStates]::LeftMouseButton,
        [Windows.DragDropEffects]::Copy,$zone.PSObject.BaseObject,[Windows.Point]::new(32,32)))
    $drag.RoutedEvent = [Windows.DragDrop]::PreviewDropEvent
    $zone.RaiseEvent($drag)
    Wait-Krita { $window.FindName('OpenButton').IsEnabled -and $cards.Items.Count -eq 11 }
    Assert-Krita ($drag.Effects -eq 'Copy' -and $cards.IsVisible -and !$view.FindName('SetControls').IsVisible) 'Krita multi-drop and no set controls'
    $view.FindName('Search').Text = 'solo.kpp'
    Assert-Krita ($cards.Items.Count -eq 1 -and $cards.SelectedItem.Name -eq 'Solo') 'search by source'
    $view.FindName('Search').Text = 'first'
    Assert-Krita ($cards.Items.Count -eq 1 -and $cards.SelectedItem.Resources[0].Label -match 'Spitze') 'search by name'
    $theme = $window.FindName('ThemeToggle')
    $theme.GetType().GetMethod('OnClick',$flags).Invoke($theme,@())
    $bench.GetType().GetMethod('SwitchLanguage',$flags).Invoke($bench,@($true))
    Wait-Krita { $view.FindName('Title').Text -eq 'Brush presets' }
    Assert-Krita ($theme.IsChecked -and $cards.SelectedItem.Resources[0].Label -match 'Tip 1') 'English and dark theme'
    $detail = [BrushViewer.DetailWindow].GetConstructors($flags)[0].Invoke(@($window,$lib.Brushes[0]))
    $detail.Show()
    $detail.GetType().GetMethod('ChangeZoom',$flags).Invoke($detail,@([double]2))
    $detail.Close()
    Invoke-KritaButton $view.FindName('ResourcesView')
    $entries = $bench.GetType().GetField('entries',$flags).GetValue($bench)
    Assert-Krita ($entries.Count -eq 5) 'only embedded originals in tip gallery'
    $entries[0].Marked = $true
    $entries[2].Marked = $true
    Assert-Krita ($window.FindName('CompareStrokesButton').IsEnabled) 'stroke comparison'
    Invoke-KritaButton $window.FindName('AddMarksToPackButton')
    $pack = $bench.GetType().GetField('pack',$flags).GetValue($bench)
    $items = $pack.GetType().GetField('Items',$flags).GetValue($pack)
    Assert-Krita ($items.Count -eq 2) 'add both tips to pack'
    $tips = [BrushViewer.BrushTip[]]@($items | ForEach-Object { $_.GetType().GetProperty('Tip',$flags).GetValue($_) })
    $oraFile = (Join-Path $directory 'Krita.ora').PSObject.BaseObject
    $ora = [Enum]::Parse($app.GetType('BrushViewer.PackFormat'),'Ora')
    $app.GetType('BrushViewer.BrushPackFiles').GetMethod('Save',$static).Invoke($null,@($tips,'Krita',$oraFile,$ora,[BrushViewer.BrushImageFormat]::Png,0,$false,[Threading.CancellationToken]::None,$null))
    $zip = [IO.Compression.ZipFile]::OpenRead($oraFile)
    try { Assert-Krita (@($zip.Entries | Where-Object FullName -like 'data/*.png').Count -eq 2) 'two ORA layers' } finally { $zip.Dispose() }
    $batch = [IO.Directory]::CreateDirectory((Join-Path $directory 'batch')).FullName
    $task = $bench.GetType().GetMethod('ExportBatchAsync',$flags).Invoke($bench,@($entries.ToArray(),[BrushViewer.BrushImageFormat]::Png,$batch,0))
    Wait-Krita { $task.IsCompleted }
    $task.GetAwaiter().GetResult() | Out-Null
    Assert-Krita ([IO.Directory]::GetFiles($batch,'*.png').Length -eq 5) 'batch export'
    Invoke-KritaButton $window.FindName('ClearLibraryButton')
    Test-KritaCatalog
    $window.Close()
    $window = $null
    if ($SampleFolder) { Test-KritaOriginals }
    Write-Output 'OK: KPP and bundle, missing and ambiguous references, exact pixels, catalog, UI, zoom, batch, packs and ORA.'
} finally {
    if ($window) { $window.Close() }
    foreach ($file in [IO.Directory]::EnumerateFiles($directory,'*',[IO.SearchOption]::AllDirectories)) { [IO.File]::Delete($file) }
    foreach ($child in [IO.Directory]::GetDirectories($directory)) { [IO.Directory]::Delete($child) }
    [IO.Directory]::Delete($directory)
}
