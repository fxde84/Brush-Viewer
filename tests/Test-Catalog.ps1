param([string] $Session, [string] $Folder)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$sample = Join-Path $root 'assets\Beispielsammlung.abr'

function Assert-Catalog([bool] $ok, [string] $message) {
    if (!$ok) { throw $message }
}

if (!$Session) {
    $directory = Join-Path ([IO.Path]::GetTempPath()) ('FXCatalog-' + [Guid]::NewGuid().ToString('N'))
    $nested = Join-Path $directory 'Brushes\Nested'
    [void][IO.Directory]::CreateDirectory($nested)
    try {
        $path = Join-Path $nested 'Source.abr'
        $renamed = Join-Path $nested 'Moved.abr'
        [IO.File]::Copy($sample, $path)
        foreach ($stage in 'Save','Reopen','Moved','Changed','Missing','Restored') {
            if ($stage -eq 'Moved') { [IO.File]::Move($path,$renamed) }
            if ($stage -eq 'Changed') { [IO.File]::AppendAllText($renamed,'extra') }
            if ($stage -eq 'Missing') { [IO.File]::Move($renamed,$renamed + '.offline') }
            if ($stage -eq 'Restored') { [IO.File]::Move($renamed + '.offline',$renamed) }
            powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File $PSCommandPath -Session $stage -Folder $directory
            if ($LASTEXITCODE -ne 0) { throw "Catalog test failed in $stage" }
        }
        Write-Output 'OK: independent application sessions, recursive indexing, favorite/tag search, direct opening, moves, changes and missing sources.'
    } finally {
        foreach ($file in [IO.Directory]::EnumerateFiles($directory,'*',[IO.SearchOption]::AllDirectories)) { [IO.File]::Delete($file) }
        [IO.Directory]::Delete($nested)
        [IO.Directory]::Delete((Join-Path $directory 'Brushes'))
        [IO.Directory]::Delete($directory)
    }
    return
}

Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$assembly = [Reflection.Assembly]::LoadFrom((Join-Path $root 'dist\FX Brush Viewer.exe'))
$flags = [Reflection.BindingFlags]'NonPublic,Instance'
$dispatcher = [Windows.Threading.Dispatcher]::CurrentDispatcher
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($dispatcher))
$application = [Windows.Application]::new()
$application.ShutdownMode = 'OnExplicitShutdown'
$settings = (Join-Path $Folder 'appearance.txt').PSObject.BaseObject
$catalogFile = (Join-Path $Folder 'library.json').PSObject.BaseObject
[IO.File]::WriteAllText((Join-Path $Folder 'language.txt'), 'de')
$bench = [BrushViewer.Workbench].GetConstructor($flags,$null,[type[]]@([string]),$null).Invoke(@($settings))
$main = $bench.Window
$main.Show()
$expected = [BrushViewer.BrushFiles]::Read($sample).Brushes[4].Name

function Read-CatalogSource([string] $filePath) {
    $stream = [IO.File]::OpenRead($filePath)
    try { return $sourceType.GetMethod('Read',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,@($filePath.PSObject.BaseObject,$stream)) }
    finally { $stream.Dispose() }
}

function Write-CatalogSample([string] $filePath, [string[]] $names) {
    $tip = [BrushViewer.BrushTip]::new()
    $tip.Width = $tip.Height = 1
    $tip.Alpha = [byte[]]@(123)
    $stream = [IO.File]::Create($filePath)
    try {
        $header = [Text.Encoding]::ASCII.GetBytes("Test`n$($names.Count) ncells:$($names.Count)`n")
        $stream.Write($header,0,$header.Length)
        foreach ($name in $names) {
            $tip.Name = $name
            [BrushViewer.GimpBrushes]::WriteGbr($stream,$tip)
        }
    } finally { $stream.Dispose() }
}

function Test-CatalogTwins {
    $sourceType = $assembly.GetType('BrushViewer.CatalogSource')
    $rows = $sourceType.GetField('Brushes',$flags)
    $pipe = Join-Path $Folder 'Twins.gih'
    Write-CatalogSample $pipe @('A','B')
    $oldSource = Read-CatalogSource $pipe
    $rows.GetValue($oldSource)[0].Tags = 'Only A'
    $rows.GetValue($oldSource)[1].Favorite = $true
    Write-CatalogSample $pipe @('B')
    $newSource = Read-CatalogSource $pipe
    $sourceType.GetMethod('Restore',$flags).Invoke($newSource,@($oldSource))
    $restored = $rows.GetValue($newSource)
    Assert-Catalog ($restored.Count -eq 2 -and $restored[0].Name -ceq 'B' -and $restored[0].Available -and
        $restored[0].Favorite -and !$restored[0].Tags) 'surviving identical tip keeps only its own assignments'
    Assert-Catalog ($restored[1].Name -ceq 'A' -and !$restored[1].Available -and
        $restored[1].Tags -ceq 'Only A') 'removed identical tip retains its unavailable tag entry'
    Write-CatalogSample $pipe @('B','A')
    $returned = Read-CatalogSource $pipe
    $sourceType.GetMethod('Restore',$flags).Invoke($returned,@($newSource))
    $items = $rows.GetValue($returned)
    Assert-Catalog ($items.Count -eq 2 -and $items[0].Favorite -and $items[1].Tags -ceq 'Only A' -and
        $items[1].Available) 'returning tip recovers assignments after reordering'
}

function Wait-Catalog([scriptblock] $condition) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do {
        $dispatcher.Invoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,[Action]{})
        if (& $condition) { return }
        Start-Sleep -Milliseconds 10
    } while ($clock.Elapsed.TotalSeconds -lt 20)
    throw 'Timed out waiting for the library window'
}

function Invoke-CatalogClick($button) {
    $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent,$button))
}

try {
    if ($Session -eq 'Save') {
        Test-CatalogTwins
        $type = $assembly.GetType('BrushViewer.CatalogWindow')
        $dialog = $type.GetConstructors($flags)[0].Invoke(@($main,$catalogFile))
        $window = $type.GetField('window',$flags).GetValue($dialog)
        $window.Show()
        Wait-Catalog { $window.FindName('Refresh').IsEnabled }
        $folderPath = (Join-Path $Folder 'Brushes').PSObject.BaseObject
        $task = $type.GetMethod('Refresh',$flags).Invoke($dialog,@($folderPath,$false))
        Wait-Catalog { $task.IsCompleted }
        $null = $task.GetAwaiter().GetResult()
        $list = $window.FindName('Results')
        Assert-Catalog ($list.Items.Count -eq 9) 'all tips found in subfolder'
        $list.SelectedIndex = 4
        Wait-Catalog { $null -ne $window.FindName('Preview').Source }
        $window.FindName('Favorite').IsChecked = $true
        $window.FindName('Tags').Text = 'Lasur, WetEdge, wetedge'
        Invoke-CatalogClick $window.FindName('Save')
        Assert-Catalog ($list.SelectedItem.Favorite -and $list.SelectedItem.Tags -ceq 'Lasur, WetEdge') 'favorite and distinct tags'
        $window.Close()
    } else {
        $state = @{ error = $null; selected = $false }
        $timer = [Windows.Threading.DispatcherTimer]::new()
        $timer.Interval = [TimeSpan]::FromMilliseconds(40)
        $timer.Add_Tick({
            $window = $main.OwnedWindows | Where-Object { $_.IsVisible -and $_.FindName('Results') } | Select-Object -First 1
            if (!$window -or !$window.FindName('Refresh').IsEnabled) { return }
            $timer.Stop()
            try {
                $window.FindName('Search').Text = 'WETEDGE'
                $favorites = $window.FindName('Favorites')
                $favorites.IsChecked = $true
                Invoke-CatalogClick $favorites
                $list = $window.FindName('Results')
                Assert-Catalog ($list.Items.Count -eq 1 -and $list.SelectedItem.Name -ceq $expected) 'find tagged brush after restart'
                $item = $list.SelectedItem
                if ($Session -eq 'Moved') { Assert-Catalog ($item.FileName -eq 'Moved.abr' -and $item.Status -match 'Verschoben') 'relocated file' }
                if ($Session -eq 'Changed') { Assert-Catalog ($item.Status -match 'ge.ndert') 'changed file' }
                if ($Session -eq 'Missing') {
                    Assert-Catalog (!$item.Available -and !$window.FindName('Open').IsEnabled -and $item.Status -match 'fehlt') 'missing source retains tags'
                    $window.Close()
                } else {
                    Assert-Catalog $item.Available 'brush can open'
                    $state.selected = $true
                    Invoke-CatalogClick $window.FindName('Open')
                }
            } catch { $state.error = $_; $window.Close() }
        })
        $timer.Start()
        try { Invoke-CatalogClick $main.FindName('DropCatalogButton') } finally { $timer.Stop() }
        if ($state.error) { throw $state.error }
        if ($Session -ne 'Missing') {
            Assert-Catalog $state.selected 'modal selection'
            Wait-Catalog { $main.FindName('TipName').Text -ceq $expected -and $main.FindName('OpenButton').IsEnabled }
            Assert-Catalog ($main.FindName('CatalogButton').IsVisible) 'library accessible from the gallery'
        }
    }
    Write-Output "OK: $Session"
} finally { $main.Close() }
