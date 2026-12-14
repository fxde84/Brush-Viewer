$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
$app = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot '..\dist\FX Brush Viewer.exe'))
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$static = [Reflection.BindingFlags]'Static,NonPublic'
$dispatcher = [Windows.Threading.Dispatcher]::CurrentDispatcher
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($dispatcher))
$ui = [Windows.Application]::new()
$ui.ShutdownMode = 'OnExplicitShutdown'
$directory = [IO.Directory]::CreateDirectory((Join-Path ([IO.Path]::GetTempPath()) ('FX-Abr-' + [guid]::NewGuid().ToString('N')))).FullName
$folder = [IO.Directory]::CreateDirectory((Join-Path $directory 'nested')).FullName
$file = (Join-Path $directory 'library.json').PSObject.BaseObject
$path = Join-Path $folder 'Source.abr'
$catalogType = $app.GetType('BrushViewer.BrushCatalog')
$sourceType = $app.GetType('BrushViewer.CatalogSource')

function Assert-Abr([bool] $ok, [string] $message) {
    if (!$ok) { throw $message }
}

function Wait-Abr([scriptblock] $condition) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do {
        $dispatcher.Invoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,[Action]{})
        if (& $condition) { return }
        Start-Sleep -Milliseconds 10
    } while ($clock.Elapsed.TotalSeconds -lt 15)
    throw "Timeout waiting for $condition"
}

function Invoke-AbrClick($button) {
    $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent,$button))
}

function Read-AbrExample([string] $name) {
    [BrushViewer.AbrReader]::Read((Join-Path $PSScriptRoot "$name.abr"))
}

function Test-Paper {
    $lib = Read-AbrExample paper
    $rows = $lib.Presets
    $gray = $rows[1].Resources[1]
    $rgb = $rows[6].Resources[1]
    Assert-Abr ($rows.Count -eq 14 -and $rows[0].Resources.Count -eq 1 -and $lib.Brushes.Count -eq 1) 'inactive paper and gallery'
    Assert-Abr ($gray.Embedded -and $gray.Thumbnail.PixelWidth -eq 16 -and
        [object]::ReferenceEquals($gray.Tip,$rows[2].Resources[1].Tip)) 'shared paper preview'
    Assert-Abr (($gray.Tip.Bgra[0..3] -join ',') -eq '32,32,32,255') 'grayscale'
    $pixels = $rgb.Tip.Bgra
    for ($i=0; $i -lt 256; $i++) {
        $green = if ($i % 16 -lt 4) { 32 } elseif ($i % 16 -lt 8) { 128 } else { 224 }
        Assert-Abr (($pixels[(4*$i)..(4*$i+3)] -join ',') -eq "77,$green,$i,192") 'RGB PackBits with alpha'
    }
    $image = "$directory\paper.png"
    [BrushViewer.BrushImages]::Save($rgb.Tip,$image,'Png',$false)
    $stream = [IO.File]::OpenRead($image)
    try { $png = [Windows.Media.Imaging.BitmapFrame]::Create($stream,'PreservePixelFormat','OnLoad') }
    finally { $stream.Dispose() }
    $copy = [byte[]]::new(1024)
    $png.CopyPixels($copy,64,0)
    Assert-Abr ($png.PixelWidth -eq 16 -and $png.PixelHeight -eq 16 -and
        [Convert]::ToBase64String($copy) -ceq [Convert]::ToBase64String($pixels)) 'lossless PNG'
    $other = Read-AbrExample paper-other
    Assert-Abr ($other.Presets[0].Resources[1].Tip.Bgra[0] -eq 224 -and $gray.Tip.Bgra[0] -eq 32) 'same name and ID in different sources'
    $broken = Read-AbrExample paper-errors
    Assert-Abr ($broken.Presets.Count -eq 5 -and $broken.Presets[4].Resources[1].Embedded) 'recover next record'
    foreach ($row in $broken.Presets[0..3]) {
        Assert-Abr (!$row.Resources[1].Embedded -and !$row.Resources[1].Thumbnail) 'missing, ambiguous, damaged, oversized'
    }
    $changed = "$directory\paper.abr"
    Copy-Item (Join-Path $PSScriptRoot 'paper.abr') $changed
    $stale = [BrushViewer.AbrReader]::Read($changed).Presets[1].Resources[1].Tip
    [IO.File]::AppendAllText($changed,'changed')
    $failed = $false
    try { [BrushViewer.BrushImages]::Save($stale,"$directory\stale.png",'Png',$false) }
    catch { $failed = $_.Exception.GetBaseException() -is [IO.IOException] }
    Assert-Abr ($failed -and !(Test-Path "$directory\stale.png")) 'changed source'
}

function New-OldCatalog([string] $name) {
    [IO.File]::Copy((Join-Path $PSScriptRoot "$name.abr"),$path,$true)
    $lib = [BrushViewer.AbrReader]::Read($path)
    $id = $sourceType.GetMethod('TipIdentity',$static).Invoke($null,@($lib.Brushes[0]))
    $hash = [Convert]::ToBase64String([Security.Cryptography.SHA256]::Create().ComputeHash([IO.File]::ReadAllBytes($path)))
    $old = @{ Folders=@($folder); Sources=@(@{
        Path=$path; Length=([IO.FileInfo]$path).Length; Modified=[IO.File]::GetLastWriteTimeUtc($path).Ticks
        Fingerprint=$hash; Brushes=@(@{Name=$lib.Brushes[0].Name; Index=0; Identity=$id; Favorite=$true; Tags='Ink'})
    })}
    [IO.File]::WriteAllText($file,($old | ConvertTo-Json -Depth 6))
}

function Read-AbrCatalog {
    $catalog = $catalogType.GetMethod('Read',$static).Invoke($null,@($file))
    $errors = [Collections.Generic.List[string]]::new()
    $changed = $catalogType.GetMethod('Refresh',$flags).Invoke($catalog,@($false,$errors,[Threading.CancellationToken]::None))
    Assert-Abr (!$errors.Count) ($errors -join ',')
    if ($changed) { $null = $catalogType.GetMethod('Save',$flags).Invoke($catalog,@($file)) }
    $sources = $catalogType.GetField('Sources',$flags).GetValue($catalog)
    Assert-Abr ($sources.Count -eq 1) 'one source after moving'
    $sourceType.GetField('Brushes',$flags).GetValue($sources[0])
}

try {
    Test-Paper
    $lib = Read-AbrExample shared
    Assert-Abr ($lib.Presets.Count -eq 2 -and $lib.Brushes.Count -eq 1) 'two cards, one mask'
    # File-backed masks and their previews must not consume the resident image budget.
    $readFiles = [BrushViewer.Workbench].GetMethod('ReadFiles',$static)
    $files = [string[]]@((Join-Path $PSScriptRoot 'shared.abr'),(Join-Path $PSScriptRoot 'procedural.abr'))
    $paths = [Collections.Generic.HashSet[string]]::new()
    $none = [Threading.CancellationToken]::None
    foreach ($count in 19994,19995,19996) {
        $batch = $readFiles.Invoke($null,@($files,$paths,$count,([long]512MB),$none,$null))
        $expected = if ($count -gt 19995) { 1 } else { 2 }
        Assert-Abr ($batch.Libraries.Count -eq $expected) "combined entry count at $count"
    }
    Assert-Abr ($batch.Warnings.Count -eq 1 -and $batch.Warnings[0].Message -notmatch '512') 'separate entry warning'
    $a,$b = $lib.Presets
    Assert-Abr ($a.Preview -and [object]::ReferenceEquals($a.Preview,$b.Preview)) 'shared preview cache'
    Assert-Abr ($a.Name -ceq 'Lasur breit' -and $b.Name -ceq 'Sprenkel fein') 'descriptor order'
    Assert-Abr ([object]::ReferenceEquals($a.Resources[0].Tip,$b.Resources[0].Tip)) 'shared bitmap'
    Assert-Abr ($a.Settings[0].Display -ceq '10 %' -and $b.Settings[0].Display -ceq '85 %' -and
        $b.Settings[1].Display -match '^35' -and $b.Settings[0].Origin -match 'Spcn') 'settings, source and units'
    Assert-Abr (($lib.Brushes[0].Alpha -join ',') -ceq '0,1,150,255') 'original mask'
    $dual = Read-AbrExample dynamics
    $wet = $dual.Presets[0]
    Assert-Abr ($wet.Resources.Count -eq 3 -and $wet.Resources[0].Tip.Alpha[0] -eq 0 -and
        $wet.Resources[1].Tip.Alpha[0] -eq 11 -and !$wet.Resources[2].Embedded -and
        $wet.Resources[2].Detail -match 'pattern-reference') 'dual tip links and pattern reference'
    Assert-Abr ($wet.Settings[0].Display -ceq '25 %' -and ($wet.Settings.Display -contains '41 %') -and
        ($wet.Settings.Origin -contains 'szVr/bVTy') -and ($wet.Settings.Origin -contains 'opVr/bVTy')) 'source spacing and pressure controls'
    $png = Join-Path $directory 'Mask.png'
    [BrushViewer.BrushImages]::Save($wet.Resources[0].Tip,$png,'Png',$false)
    $mixed = [string[]]@($files[0],$png)
    $batch = $readFiles.Invoke($null,@($mixed,$paths,0,([long]512MB),$none,$null))
    Assert-Abr ($batch.Libraries.Count -eq 1 -and $batch.Warnings.Count -eq 1 -and
        $batch.Warnings[0].Message -match '512') 'separate resident memory warning'
    $saved = [BrushViewer.BrushFiles]::Read($png).Brushes[0]
    Assert-Abr ($saved.Width -eq 2 -and $saved.Height -eq 2 -and ($saved.Bgra[3,7,11,15] -join ',') -ceq '0,1,150,255') 'PNG alpha at original size'
    $pngHash = (Get-FileHash -LiteralPath $png).Hash
    foreach ($pass in 1..3) {
        [BrushViewer.BrushImages]::Save($wet.Resources[0].Tip,$png,'Png',$true)
        Assert-Abr ((Get-FileHash -LiteralPath $png).Hash -eq $pngHash) "repeat export $pass"
    }
    $other = Read-AbrExample procedural
    Assert-Abr ($other.Presets.Count -eq 2 -and $other.Brushes.Count -eq 0 -and $other.Presets[0].Preview -and
        !$other.Presets[1].Preview -and !$other.Presets[0].Resources[0].Embedded) 'computed simulation and missing reference'
    Assert-Abr ($other.Presets[1].Settings[0].Display -match '^25 % .+FX') 'wrong unit uses explicit fallback'
    $ambiguous = Read-AbrExample ambiguous
    Assert-Abr (!$ambiguous.Presets[0].Resources[0].Embedded -and $ambiguous.Warnings.Count) 'ambiguous mask'
    $broken = Read-AbrExample damaged
    Assert-Abr ($broken.Presets.Count -eq 1 -and $broken.Brushes.Count -eq 1 -and $broken.Warnings.Count) 'partial descriptor'
    New-OldCatalog unique
    $before = [IO.File]::ReadAllText($file)
    $rows = @(Read-AbrCatalog)
    Assert-Abr ($rows.Count -eq 1 -and $rows[0].Favorite -and $rows[0].Tags -eq 'Ink' -and $rows[0].Available) 'unique migration'
    Assert-Abr ([IO.File]::ReadAllText("$file.pre-abr.bak") -ceq $before) 'exact catalog backup'
    New-OldCatalog damaged
    $damagedCatalog = [IO.File]::ReadAllText($file)
    $rows = @(Read-AbrCatalog)
    $backups = @(Get-ChildItem -LiteralPath $directory -Filter 'library.json.pre-abr-*.bak')
    Assert-Abr ($backups.Count -eq 1 -and [IO.File]::ReadAllText($backups[0].FullName) -ceq $damagedCatalog -and
        [IO.File]::ReadAllText("$file.pre-abr.bak") -ceq $before) 'backup collision preserves both originals'
    $null = Read-AbrCatalog
    Assert-Abr (@(Get-ChildItem -LiteralPath $directory -Filter 'library.json.pre-abr-*.bak').Count -eq 1) 'backup only once'
    Assert-Abr ($rows.Count -eq 2 -and !$rows[0].Favorite -and !$rows[1].Available -and $rows[1].Favorite) 'partial list cannot imply a unique match'
    # The source can be offline during the very first refresh after an update.
    New-OldCatalog unique
    $offline = "$path.offline"
    [IO.File]::Move($path,$offline)
    $rows = @(Read-AbrCatalog)
    Assert-Abr ($rows.Count -eq 1 -and !$rows[0].Available -and $rows[0].Favorite -and
        $rows[0].Tags -eq 'Ink') 'offline legacy source retains annotations'
    $savedBackups = @(Get-ChildItem -LiteralPath $directory -Filter 'library.json.pre-abr*.bak')
    [IO.File]::Move($offline,$path)
    $rows = @(Read-AbrCatalog)
    Assert-Abr ($rows.Count -eq 1 -and $rows[0].Available -and $rows[0].Favorite -and
        $rows[0].Tags -eq 'Ink' -and $rows[0].Name -ceq 'Sprenkel fein') 'migrate when source returns'
    Assert-Abr ($savedBackups.Count -eq 3 -and
        @(Get-ChildItem -LiteralPath $directory -Filter 'library.json.pre-abr*.bak').Count -eq $savedBackups.Count) 'one backup even when offline'

    New-OldCatalog shared
    $rows = @(Read-AbrCatalog)
    Assert-Abr ($rows.Count -eq 3 -and !$rows[0].Favorite -and !$rows[1].Favorite -and
        !$rows[2].Available -and $rows[2].Favorite -and $rows[2].Tags -eq 'Ink') 'no name or index guess'
    [IO.File]::WriteAllText((Join-Path $directory 'language.txt'), 'de')
    [IO.File]::WriteAllText((Join-Path $directory 'appearance.txt'), 'light')
    $constructor = [BrushViewer.Workbench].GetConstructor($flags,$null,[type[]]@([string]),$null)
    $bench = $constructor.Invoke(@((Join-Path $directory 'appearance.txt').PSObject.BaseObject))
    $main = $bench.Window
    $main.Show()
    $type = $app.GetType('BrushViewer.CatalogWindow')
    $dialog = $type.GetConstructors($flags)[0].Invoke(@($main,$file))
    $window = $type.GetField('window',$flags).GetValue($dialog)
    $window.Show()
    Wait-Abr { $window.FindName('Refresh').IsEnabled }
    $list = $window.FindName('Results')
    $list.SelectedIndex = 0
    $window.FindName('Tags').Text = 'Water'
    Invoke-AbrClick $window.FindName('Save')
    $list.SelectedIndex = 1
    $window.FindName('Tags').Text = 'Fine'
    Invoke-AbrClick $window.FindName('Save')
    $list.SelectedIndex = 2
    $targets = $window.FindName('Targets')
    Assert-Abr ($targets.IsVisible -and $targets.Items.Count -eq 2 -and $targets.SelectedIndex -eq -1) 'explicit choice'
    $targets.SelectedIndex = 1
    Wait-Abr { $null -ne $window.FindName('Preview').Source }
    Invoke-AbrClick $window.FindName('Assign')
    Assert-Abr ($list.Items.Count -eq 2 -and $list.SelectedItem.Name -ceq 'Sprenkel fein') 'resolve orphan'
    $window.Close()
    [IO.File]::Copy((Join-Path $PSScriptRoot 'reordered.abr'),$path,$true)
    [IO.File]::SetLastWriteTimeUtc($path,[DateTime]::UtcNow.AddMinutes(-1))
    $rows = @(Read-AbrCatalog)
    Assert-Abr ($rows[0].Name -eq 'Sprenkel fein' -and $rows[0].Favorite -and $rows[0].Tags -ceq 'Fine, Ink' -and
        !$rows[1].Favorite -and $rows[1].Tags -ceq 'Water') 'reorder preserves assignments'
    $moved = Join-Path $folder 'Moved.abr'
    [IO.File]::Move($path,$moved)
    $rows = @(Read-AbrCatalog)
    Assert-Abr ($rows[0].FileName -eq 'Moved.abr' -and $rows[0].GetType().GetMethod('Matches',$flags).Invoke($rows[0],@('ink',$true))) 'find by tag after move'
    $view = $main.FindName('ProcreateHost').Content
    $cards = $view.FindName('Cards')
    foreach ($row in $rows) {
        $task = $bench.GetType().GetMethod('OpenCatalogBrush',$flags).Invoke($bench,@($row.PSObject.BaseObject))
        Wait-Abr { $task.IsCompleted }
        $null = $task.GetAwaiter().GetResult()
        Assert-Abr ($cards.SelectedItem.Name -ceq $row.Name -and $cards.IsVisible) 'direct open'
    }
    $view.FindName('Search').Text = 'sprenkel'
    Wait-Abr { $cards.Items.Count -eq 1 -and $view.FindName('Settings').Items.Count -eq 2 }
    Assert-Abr ($cards.SelectedItem.Settings[0].Label -ceq 'Abstand' -and !$view.FindName('SetControls').IsVisible) 'German, presets only'
    $theme = $main.FindName('ThemeToggle')
    $theme.GetType().GetMethod('OnClick',$flags).Invoke($theme,@())
    $bench.GetType().GetMethod('SwitchLanguage',$flags).Invoke($bench,@($true))
    Wait-Abr { $theme.IsChecked -and $view.FindName('Title').Text -eq 'Brush presets' }
    Assert-Abr ($cards.SelectedItem.Settings[0].Label -ceq 'Spacing') 'English dark theme'
    Invoke-AbrClick $view.FindName('ResourcesView')
    Assert-Abr ($bench.GetType().GetField('entries',$flags).GetValue($bench).Count -eq 1) 'one gallery entry'
    Invoke-AbrClick $main.FindName('ClearLibraryButton')
    $twins = Join-Path $PSScriptRoot 'twins.abr'
    $inputFile = [IO.File]::OpenRead($twins)
    try { $source = $sourceType.GetMethod('Read',$static).Invoke($null,@($twins.PSObject.BaseObject,$inputFile)) }
    finally { $inputFile.Dispose() }
    $twin = $sourceType.GetField('Brushes',$flags).GetValue($source)[1]
    $task = $bench.GetType().GetMethod('OpenCatalogBrush',$flags).Invoke($bench,@($twin))
    Wait-Abr { $task.IsCompleted }
    $null = $task.GetAwaiter().GetResult()
    Assert-Abr ($cards.SelectedIndex -eq 1) 'directly open second byte-identical descriptor'
    $files = [string[]]@((Join-Path $PSScriptRoot 'procedural.abr'),(Join-Path $PSScriptRoot 'single.kpp'))
    $zone = $main.FindName('LibraryWorkspace')
    $data = [Windows.DataObject]::new()
    $data.SetData([Windows.DataFormats]::FileDrop,$files)
    $ctor = [Windows.DragEventArgs].GetConstructors($flags) | Where-Object { $_.GetParameters().Length -eq 5 }
    $drag = $ctor.Invoke([object[]]@($data,[Windows.DragDropKeyStates]::LeftMouseButton,
        [Windows.DragDropEffects]::Copy,$zone.PSObject.BaseObject,[Windows.Point]::new(32,32)))
    $drag.RoutedEvent = [Windows.DragDrop]::PreviewDropEvent
    $zone.RaiseEvent($drag)
    Wait-Abr { $main.FindName('OpenButton').IsEnabled -and $cards.Items.Count -eq 5 }
    Assert-Abr ($cards.Items[2].Name -eq 'Rund' -and $cards.Items[4].Format -eq 'KPP') 'mixed drop with no ABR raster images'
    Write-Output 'OK: ABR descriptors, links, simulation, fallback, migration, manual choice, reorder, move, direct selection and UI.'
} finally {
    if ($main) { $main.Close() }
    foreach ($item in [IO.Directory]::EnumerateFiles($directory,'*',[IO.SearchOption]::AllDirectories)) { [IO.File]::Delete($item) }
    [IO.Directory]::Delete($folder)
    [IO.Directory]::Delete($directory)
}
