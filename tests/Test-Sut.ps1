param([string] $SampleArchive, [string] $MaterialFolder)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem, PresentationFramework
$project = Split-Path -Parent $PSScriptRoot
$app = [Reflection.Assembly]::LoadFrom((Join-Path $project 'dist\FX Brush Viewer.exe'))
$directory = Join-Path ([IO.Path]::GetTempPath()) ('FX-SUT-' + [guid]::NewGuid().ToString('N'))
$folder = [IO.Directory]::CreateDirectory((Join-Path $directory 'nested')).FullName
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$static = [Reflection.BindingFlags]'Static,NonPublic'
$dispatcher = [Windows.Threading.Dispatcher]::CurrentDispatcher
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($dispatcher))
$ui = [Windows.Application]::new()
$ui.ShutdownMode = 'OnExplicitShutdown'

function Assert-Sut([bool] $ok, [string] $message) {
    if (!$ok) { throw $message }
}

function Expand-Sut([string] $name, [string] $target) {
    $stream = [IO.Compression.GZipStream]::new([IO.File]::OpenRead((Join-Path $PSScriptRoot "$name.sut.gz")), [IO.Compression.CompressionMode]::Decompress)
    $output = [IO.File]::Create($target)
    try { $stream.CopyTo($output) } finally { $output.Dispose(); $stream.Dispose() }
}

function Wait-Sut([scriptblock] $condition) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do {
        $dispatcher.Invoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,[Action]{})
        if (& $condition) { return }
        Start-Sleep -Milliseconds 10
    } while ($clock.Elapsed.TotalSeconds -lt 20)
    throw 'Timed out waiting for the SUT view'
}

function Invoke-SutButton($button) {
    $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent,$button))
}

function Add-SutDigests($lib, $digests, $sha) {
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

function Test-SutSamples {
    $expected = [ordered]@{
        'Smear.sut' = '93a0887777c76eb0a6b4e5f55f90602e1c2268ede466950b50ddc1cafba3d92b'
        'Sample.sut' = '23c2637dcb3e07c754e947a5ee0a8ae9f473317132f0c6654d41e1b720055814'
        'Perlenkette.sut' = '3e310746d9d732f24d270f00e42d97c66c41a655931c1270097c4666b50fee95'
    }
    $sources = [string[]]@($expected.Keys | ForEach-Object { (Resolve-Path -LiteralPath (Join-Path $MaterialFolder $_)).ProviderPath })
    Invoke-SutButton $window.FindName('ClearLibraryButton')
    $task = $bench.OpenFilesAsync($sources)
    Wait-Sut { $task.IsCompleted }
    $task.GetAwaiter().GetResult() | Out-Null
    Assert-Sut ($cards.Items.Count -eq 3 -and $entries.Count -eq 9) 'three SUT presets and nine resources'
    $view.FindName('Search').Text = 'sample.sut'
    Assert-Sut ($cards.Items.Count -eq 1 -and $cards.SelectedItem.Resources[3].Label -match 'Secondary brush.*Drawing paper') 'secondary texture'
    $view.FindName('Search').Text = ''
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        foreach ($source in $sources) {
            $name = [IO.Path]::GetFileName($source)
            $lib = [BrushViewer.BrushFiles]::Read($source)
            Assert-Sut ($lib.Preset.Preview -and !$lib.Warnings.Count) $name
            $digests = [IO.MemoryStream]::new()
            try {
                Add-SutDigests $lib $digests $sha
                $digests.Position = 0
                $digest = [BitConverter]::ToString($sha.ComputeHash($digests)).Replace('-','')
                Assert-Sut ($digest -eq $expected[$name]) "$name dimensions and BGRA ($digest)"
            } finally { $digests.Dispose() }
        }
    } finally { $sha.Dispose() }
    Write-Output 'OK: real SUT materials, three cards and nine original PNGs including color and dual brush textures.'
}

# Optional local check. The public collection is never bundled or fetched by CI.
function Test-SutArchive {
    Assert-Sut ((Get-FileHash -LiteralPath $SampleArchive -Algorithm SHA256).Hash -eq '780f55737750c57cedddfe7c133ea68928ed0b1530655cd2a20fd7b65a695bf5') 'unexpected source archive'
    $archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $SampleArchive).ProviderPath)
    $digests = [IO.MemoryStream]::new()
    $sha = [Security.Cryptography.SHA256]::Create()
    $source = Join-Path $directory 'local.sut'
    $files = 0
    try {
        foreach ($member in $archive.Entries) {
            if ($member.Name -notlike '*.sut') { continue }
            [IO.Compression.ZipFileExtensions]::ExtractToFile($member,$source,$true)
            $lib = [BrushViewer.BrushFiles]::Read($source)
            Assert-Sut ($lib.Preset.Preview -and $lib.Brushes.Count -and !$lib.Warnings.Count) $member.Name
            $files++
            Add-SutDigests $lib $digests $sha
        }
        $digests.Position = 0
        $digest = [BitConverter]::ToString($sha.ComputeHash($digests)).Replace('-','')
        Assert-Sut ($files -eq 123 -and $digests.Length -eq 204 * 32 -and $digest -eq '7b1db7f9ae3687168f70b968b9aaf1eb4687e5c76ccd4d01e64421ef3c7f2381') "source dimensions and pixels ($files files, $digest)"
        Write-Output 'OK: 123 SUT files, 204 PNGs in reference order, dimensions and decoded pixels match independent baseline.'
    } finally { $archive.Dispose(); $sha.Dispose(); $digests.Dispose() }
}

function Test-SutMaterials {
    foreach ($case in 'conflict','duplicate','dual') {
        $path = Join-Path $directory "$case.sut"
        Expand-Sut $case $path
        $result = [BrushViewer.BrushFiles]::Read($path)
        $refs = $result.Preset.Resources
        Assert-Sut ($refs.Count -eq 4) 'two active tips and two independent textures'
        if ($case -ne 'dual') {
            Assert-Sut (!$result.Brushes.Count -and !$result.Preset.Preview -and $result.Warnings.Count) "ambiguous $case"
            continue
        }
        Assert-Sut ($result.Brushes.Count -eq 4 -and $result.Preset.Preview -and !$result.Warnings.Count) 'complete match by type and layer'
        Assert-Sut ($refs[2].Label -match 'second' -and $refs[3].Label -match 'grain' -and $refs[0].Detail -match 'Dateiname|filename') 'dual labels and inferred match'
        for ($i = 0; $i -lt 4; $i++) {
            $png = Join-Path $directory "dual$i.png"
            [BrushViewer.BrushImages]::Save($result.Brushes[$i],$png,'Png',$false)
            $decoded = [BrushViewer.BrushFiles]::Read($png).Brushes[0]
            $expected = [byte[]]@(0,0,0,(40+$i),0,0,0,127,0,0,0,255,0,0,0,3,0,0,0,0,0,0,0,9)
            if ($i -eq 0) { $expected = [byte[]]@(7,42,171,40,81,49,255,127,200,202,205,255,0,0,0,3,30,60,90,0,0,0,0,9) }
            if ($i -eq 2) { $expected = [byte[]]@(100,100,100,42,160,160,160,127,200,200,200,255,0,0,0,3,0,0,0,0,0,0,0,9) }
            Assert-Sut ($decoded.Width -eq 3 -and $decoded.Height -eq 2 -and [Convert]::ToBase64String($decoded.Bgra) -ceq [Convert]::ToBase64String($expected)) "dual BGRA pixels $i"
        }
    }
}

function Test-SutCatalog {
    $type = $app.GetType('BrushViewer.BrushCatalog')
    $file = (Join-Path $directory 'library.json').PSObject.BaseObject
    $errors = [Collections.Generic.List[string]]::new()
    foreach ($stage in 'save','reopen','moved') {
        if ($stage -eq 'moved') { [IO.File]::Move($icon, (Join-Path $folder 'renamed.sut')) }
        $catalog = $type.GetMethod('Read',$static).Invoke($null,@($file))
        if ($stage -eq 'save') { $type.GetField('Folders',$flags).GetValue($catalog).Add($folder) }
        $null = $type.GetMethod('Refresh',$flags).Invoke($catalog,@($true,$errors,[Threading.CancellationToken]::None))
        $sources = $type.GetField('Sources',$flags).GetValue($catalog)
        Assert-Sut ($sources.Count -eq 2 -and !$errors.Count) 'two sources in nested folder'
        $items = @($sources | ForEach-Object { $_.GetType().GetField('Brushes',$flags).GetValue($_) })
        Assert-Sut ($items.Count -eq 2) 'one index entry per preset including icon-only source'
        $entry = $items | Where-Object Name -eq 'Only icon'
        if ($stage -eq 'save') {
            $entry.Favorite = $true
            $entry.Tags = 'Watercolor'
            $type.GetMethod('Save',$flags).Invoke($catalog,@($file))
        } else {
            Assert-Sut ($entry.Available -and $entry.GetType().GetMethod('Matches',$flags).Invoke($entry,@('water',$true))) 'persisted tag and favorite'
            $image = $app.GetType('BrushViewer.CatalogWindow').GetMethod('Preview',$static).Invoke($null,@($entry.PSObject.BaseObject))
            Assert-Sut ($image.PixelWidth -eq 1) 'catalog uses icon without looking up a missing tip'
        }
    }
    Assert-Sut ($entry.FileName -eq 'renamed.sut') 'unique move'
    $task = $bench.GetType().GetMethod('OpenCatalogBrush',$flags).Invoke($bench,@($entry.PSObject.BaseObject))
    Wait-Sut { $task.IsCompleted }
    $task.GetAwaiter().GetResult() | Out-Null
    Assert-Sut ($cards.SelectedItem.Source -eq 'renamed.sut') 'open a moved preset directly'
}

try {
    Test-SutMaterials
    $multi = Join-Path $folder 'sample.SUT'
    $icon = Join-Path $folder 'solo.sut'
    Expand-Sut multi $multi
    Expand-Sut icon $icon
    $lib = [BrushViewer.BrushFiles]::Read($multi)
    $resources = $lib.Preset.Resources
    Assert-Sut ($lib.Preset.Name -eq 'Test Ink' -and $lib.Preset.Preview -and $resources.Count -eq 5) 'name, material preview, references'
    Assert-Sut ($lib.Brushes.Count -eq 3 -and !$resources[2].Embedded -and !$resources[3].Embedded -and $lib.Warnings.Count -ge 2) 'missing and truncated materials, no export of thumbnails or reset data'
    Assert-Sut ($resources[2].Detail -match 'absent' -and $resources[4].Label -match 'texture') 'reference and texture'
    foreach ($i in 0,1,2) {
        $tip = $lib.Brushes[$i]
        $path = Join-Path $directory "tip$i.png"
        [BrushViewer.BrushImages]::Save($tip,$path,'Png',$false)
        $saved = [BrushViewer.BrushFiles]::Read($path).Brushes[0]
        $expected = [byte[]]@(100,100,100,(11 * ($i+1)),160,160,160,127,200,200,200,255,0,0,0,3,0,0,0,0,0,0,0,9)
        Assert-Sut ($saved.Width -eq 3 -and $saved.Height -eq 2 -and [Convert]::ToBase64String($saved.Bgra) -ceq [Convert]::ToBase64String($expected)) "original pixels $i in reference order"
    }
    $solo = [BrushViewer.BrushFiles]::Read($icon)
    Assert-Sut ($solo.Preset.Preview -and !$solo.Brushes.Count) 'tool icon is never a tip'
    $invalid = Join-Path $directory 'truncated.sut'
    [IO.File]::WriteAllBytes($invalid,[IO.File]::ReadAllBytes($multi)[0..199])
    $failed = $false
    try { [void][BrushViewer.BrushFiles]::Read($invalid) } catch [IO.InvalidDataException] { $failed = $true }
    Assert-Sut $failed 'truncated database rejected'
    [IO.File]::Delete($invalid)

    [IO.File]::WriteAllText((Join-Path $directory 'language.txt'), 'de')
    $constructor = [BrushViewer.Workbench].GetConstructor($flags,$null,[type[]]@([string]),$null)
    $bench = $constructor.Invoke(@((Join-Path $directory 'appearance.txt').PSObject.BaseObject))
    $window = $bench.Window
    $window.Show()
    $view = $window.FindName('ProcreateHost').Content
    $cards = $view.FindName('Cards')
    $zone = $window.FindName('DropZone')
    $data = [Windows.DataObject]::new()
    $data.SetData([Windows.DataFormats]::FileDrop, [string[]]@($multi,$icon))
    $constructor = [Windows.DragEventArgs].GetConstructors($flags) | Where-Object { $_.GetParameters().Length -eq 5 }
    $drag = $constructor.Invoke([object[]]@($data,[Windows.DragDropKeyStates]::LeftMouseButton,
        [Windows.DragDropEffects]::Copy,$zone.PSObject.BaseObject,[Windows.Point]::new(32,32)))
    $drag.RoutedEvent = [Windows.DragDrop]::PreviewDropEvent
    $zone.RaiseEvent($drag)
    Wait-Sut { $window.FindName('OpenButton').IsEnabled -and $cards.Items.Count -eq 2 }
    Assert-Sut ($drag.Effects -eq 'Copy' -and $cards.IsVisible -and !$view.FindName('SetControls').IsVisible) 'multi-drop and no Procreate set controls'
    $view.FindName('Search').Text = 'solo.sut'
    Assert-Sut ($cards.Items.Count -eq 1 -and $cards.SelectedItem.Name -eq 'Only icon') 'search by source'
    $view.FindName('Search').Text = 'ink'
    Assert-Sut ($cards.Items.Count -eq 1 -and $cards.SelectedItem.Resources[0].Label -match 'Spitze') 'search by name'
    $theme = $window.FindName('ThemeToggle')
    $theme.GetType().GetMethod('OnClick',$flags).Invoke($theme,@())
    $bench.GetType().GetMethod('SwitchLanguage',$flags).Invoke($bench,@($true))
    Wait-Sut { $view.FindName('Title').Text -eq 'Brush presets' }
    Assert-Sut ($theme.IsChecked -and $cards.SelectedItem.Resources[0].Label -match 'Tip 1') 'English and dark theme'
    $detail = [BrushViewer.DetailWindow].GetConstructors($flags)[0].Invoke(@($window,$lib.Brushes[0]))
    $detail.Show()
    $detail.GetType().GetMethod('ChangeZoom',$flags).Invoke($detail,@([double]2))
    $detail.Close()
    Invoke-SutButton $view.FindName('ResourcesView')
    $entries = $bench.GetType().GetField('entries',$flags).GetValue($bench)
    Assert-Sut ($entries.Count -eq 3) 'only embedded originals in tip gallery'
    $entries[0].Marked = $true
    $entries[1].Marked = $true
    Assert-Sut ($window.FindName('CompareStrokesButton').IsEnabled) 'stroke comparison'
    Invoke-SutButton $window.FindName('AddMarksToPackButton')
    $pack = $bench.GetType().GetField('pack',$flags).GetValue($bench)
    $items = $pack.GetType().GetField('Items',$flags).GetValue($pack)
    Assert-Sut ($items.Count -eq 2) 'add both tips to pack'
    $tips = [BrushViewer.BrushTip[]]@($items | ForEach-Object { $_.GetType().GetProperty('Tip',$flags).GetValue($_) })
    $oraFile = (Join-Path $directory 'Sut.ora').PSObject.BaseObject
    $ora = [Enum]::Parse($app.GetType('BrushViewer.PackFormat'),'Ora')
    $app.GetType('BrushViewer.BrushPackFiles').GetMethod('Save',$static).Invoke($null,@($tips,'SUT',$oraFile,$ora,[BrushViewer.BrushImageFormat]::Png,0,$false,[Threading.CancellationToken]::None,$null))
    $zip = [IO.Compression.ZipFile]::OpenRead($oraFile)
    try { Assert-Sut (@($zip.Entries | Where-Object FullName -like 'data/*.png').Count -eq 2) 'two ORA layers' } finally { $zip.Dispose() }
    $batch = [IO.Directory]::CreateDirectory((Join-Path $directory 'batch')).FullName
    $task = $bench.GetType().GetMethod('ExportBatchAsync',$flags).Invoke($bench,@($entries.ToArray(),[BrushViewer.BrushImageFormat]::Png,$batch,0))
    Wait-Sut { $task.IsCompleted }
    $task.GetAwaiter().GetResult() | Out-Null
    Assert-Sut ([IO.Directory]::GetFiles($batch,'*.png').Length -eq 3) 'batch export'
    Invoke-SutButton $window.FindName('ClearLibraryButton')
    Test-SutCatalog
    $mixed = Join-Path $directory 'other.brush'
    $archive = [IO.Compression.ZipFile]::Open($mixed,'Create')
    try { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$path,'Shape.png') } finally { $archive.Dispose() }
    $task = $bench.OpenFilesAsync([string[]]@($multi,$mixed,(Join-Path $project 'assets\Beispielsammlung.abr')))
    Wait-Sut { $task.IsCompleted }
    $task.GetAwaiter().GetResult() | Out-Null
    Assert-Sut ($cards.Items.Count -eq 3 -and $view.FindName('SetControls').IsVisible -and $entries.Count -eq 13) 'mixed SUT, Procreate and ABR import'
    Assert-Sut (!$cards.Items[0].CanJoinSet -and !$cards.Items[1].CanJoinSet -and $cards.Items[2].CanJoinSet) 'Procreate set membership restricted to Procreate'
    $cards.Items[2].Marked = $true
    Assert-Sut ($view.FindName('Order').Items.Count -eq 1) 'only Procreate brush added'
    if ($MaterialFolder) { Test-SutSamples }
    $window.Close()
    $window = $null
    if ($SampleArchive) { Test-SutArchive }
    Write-Output 'OK: SUT originals, order, references, broken materials, UI, zoom, catalog, batch and packs.'
} finally {
    if ($window) { $window.Close() }
    foreach ($file in [IO.Directory]::EnumerateFiles($directory,'*',[IO.SearchOption]::AllDirectories)) { [IO.File]::Delete($file) }
    foreach ($child in [IO.Directory]::GetDirectories($directory)) { [IO.Directory]::Delete($child) }
    [IO.Directory]::Delete($directory)
}
