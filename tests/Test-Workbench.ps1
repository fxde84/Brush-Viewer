param(
    [string] $BrushFile,
    [string] $ScreenshotPath,
    [string] $DarkScreenshotPath,
    [string] $DropZoneScreenshotPath,
    [string] $DarkDropZoneScreenshotPath
)

$ErrorActionPreference = 'Stop'
if ([Threading.Thread]::CurrentThread.GetApartmentState() -ne 'STA') {
    throw 'Start this test in an STA process, e.g. powershell.exe -STA -File tests\Test-Workbench.ps1.'
}
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$project = Split-Path -Parent $PSScriptRoot
$executable = Join-Path $project 'dist\FX Brush Viewer.exe'
$sampleFile = Join-Path $project 'assets\Beispielsammlung.abr'
$null = [Reflection.Assembly]::LoadFrom($executable)
$appearanceDirectory = Join-Path ([IO.Path]::GetTempPath()) ('FXBrushViewer-Test-' + [Guid]::NewGuid().ToString('N'))
$appearancePath = Join-Path $appearanceDirectory 'appearance.txt'
$languagePath = Join-Path $appearanceDirectory 'language.txt'
$flags = [Reflection.BindingFlags]'NonPublic,Instance'
$constructor = [BrushViewer.Workbench].GetConstructor($flags, $null, [type[]]@([string]), $null)
$appearanceArguments = [object[]]@($appearancePath.PSObject.BaseObject)
if ($BrushFile) { $BrushFile = (Resolve-Path -LiteralPath $BrushFile).ProviderPath }

function Assert-Test([bool] $result, [string] $description) {
    if (-not $result) { throw "Workbench test failed: $description" }
}

function Update-Ui {
    # Process queued data bindings, rendering, and continuations on the STA.
    $dispatcher.Invoke([Windows.Threading.DispatcherPriority]::ApplicationIdle, [Action]{})
}

function Wait-Until([scriptblock] $condition, [string] $description) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do {
        Update-Ui
        if (& $condition) { return }
        Start-Sleep -Milliseconds 10
    } while ($clock.Elapsed.TotalSeconds -lt 30)
    throw "Timeout waiting for $description"
}

function Wait-UiTask([Threading.Tasks.Task] $task) {
    Wait-Until { $task.IsCompleted } 'workbench operation'
    $null = $task.GetAwaiter().GetResult()
}

function Update-Layout {
    $size = [Windows.Size]::new($window.Width, $window.Height)
    $root.Measure($size)
    $root.Arrange([Windows.Rect]::new($size))
    $root.UpdateLayout()
    Update-Ui
}

function Get-Entries {
    foreach ($row in $gallery.Items) {
        foreach ($entry in $row.Items) { $entry }
    }
}

function Find-TileControl([Windows.DependencyObject] $parent, $entry, [type] $kind) {
    if ($parent -is $kind -and [object]::ReferenceEquals($parent.DataContext, $entry)) {
        return $parent
    }
    $count = [Windows.Media.VisualTreeHelper]::GetChildrenCount($parent)
    for ($i = 0; $i -lt $count; $i++) {
        $child = [Windows.Media.VisualTreeHelper]::GetChild($parent, $i)
        $found = Find-TileControl $child $entry $kind
        if ($null -ne $found) { return $found }
    }
}

function Toggle-ExportMark($entry) {
    $box = Find-TileControl $gallery $entry ([Windows.Controls.CheckBox])
    Assert-Test ($null -ne $box -and $box.Tag -eq 'ExportMark') 'per-tip export checkbox is realized'
    Toggle-CheckBox $box
}

function Toggle-CheckBox($box) {
    $box.GetType().GetMethod('OnClick', [Reflection.BindingFlags]'NonPublic,Instance').Invoke($box, @())
    Update-Ui
}

function Send-BrushDrag([Windows.FrameworkElement] $target, [Windows.RoutedEvent] $eventId, [string[]] $paths) {
    $data = [Windows.DataObject]::new()
    $data.SetData([Windows.DataFormats]::FileDrop, $paths)
    $dragConstructor = [Windows.DragEventArgs].GetConstructor($flags, $null, [type[]]@(
        [Windows.IDataObject], [Windows.DragDropKeyStates], [Windows.DragDropEffects], [Windows.DependencyObject], [Windows.Point]
    ), $null)
    $drag = $dragConstructor.Invoke([object[]]@($data, [Windows.DragDropKeyStates]::LeftMouseButton,
        [Windows.DragDropEffects]::Copy, $target.PSObject.BaseObject, [Windows.Point]::new(32, 32)))
    $drag.RoutedEvent = $eventId
    $target.RaiseEvent($drag)
    return $drag
}

function Test-StartupDropZone {
    $zone = $window.FindName('DropZone')
    $highlight = $window.FindName('DropHighlight')
    $workspace = $window.FindName('LibraryWorkspace')
    Assert-Test ($window.Title -eq 'FX Brush Viewer' -and @(Get-Entries).Count -eq 0 -and $null -eq $preview.Source) 'startup has no imported brushes'
    Assert-Test ([BrushViewer.Workbench].Assembly.GetManifestResourceNames() -notcontains 'BrushViewer.Samples') 'sample brushes are not embedded'
    Assert-Test ($zone.Visibility -eq 'Visible' -and $workspace.Visibility -eq 'Collapsed' -and
        $window.FindName('DropOpenButton').IsEnabled -and !$window.FindName('ExportButton').IsEnabled) 'startup shows an actionable drop zone'
    if ($DropZoneScreenshotPath) { Save-Screenshot $DropZoneScreenshotPath }
    if ($DarkDropZoneScreenshotPath) {
        $theme = $window.FindName('ThemeToggle')
        Toggle-CheckBox $theme
        Save-Screenshot $DarkDropZoneScreenshotPath
        Toggle-CheckBox $theme
    }

    $unsupported = Send-BrushDrag $zone ([Windows.DragDrop]::PreviewDragOverEvent) @((Join-Path $project 'README.md'))
    Assert-Test ($unsupported.Effects -eq 'None' -and $highlight.Visibility -eq 'Collapsed') 'unsupported files do not activate the drop zone'
    $multiple = Send-BrushDrag $zone ([Windows.DragDrop]::PreviewDragOverEvent) @($sampleFile, $sampleFile)
    Assert-Test ($multiple.Effects -eq 'Copy' -and $highlight.Visibility -eq 'Visible') 'multiple brush files activate the drop zone'
    $enter = Send-BrushDrag $zone ([Windows.DragDrop]::PreviewDragEnterEvent) @($sampleFile)
    Assert-Test ($enter.Effects -eq 'Copy' -and $highlight.Visibility -eq 'Visible') 'valid brush file highlights the drop zone'
    $null = Send-BrushDrag $zone ([Windows.DragDrop]::PreviewDragLeaveEvent) @($sampleFile)
    Assert-Test ($highlight.Visibility -eq 'Collapsed') 'leaving clears the highlight'

    $drop = Send-BrushDrag $zone ([Windows.DragDrop]::PreviewDropEvent) @($sampleFile)
    Assert-Test ($drop.Handled -and $drop.Effects -eq 'Copy') 'brush drop is accepted by the window'
    Wait-Until { $workspace.Visibility -eq 'Visible' -and $null -ne $preview.Source } 'dropped brush collection'
    Assert-Test ($zone.Visibility -eq 'Collapsed' -and $highlight.Visibility -eq 'Collapsed' -and
        $window.FindName('LibraryName').Text -eq [IO.Path]::GetFileName($sampleFile)) 'successful drop replaces the drop zone with the loaded collection'
    Write-Output 'OK: empty startup, drag feedback, and brush import through the drop zone.'
}

function Test-MultiDropAndPng {
    $png = Join-Path $appearanceDirectory 'Eigene-Pinselspitze.png'
    $invalid = Join-Path $appearanceDirectory 'Ungueltig.abr'
    $pixels = [byte[]]@(0, 0, 255, 0, 0, 0, 0, 128, 255, 255, 255, 255)
    $image = [Windows.Media.Imaging.BitmapSource]::Create(3, 1, 96, 96, [Windows.Media.PixelFormats]::Bgra32, $null, $pixels, 12)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($image))
    $stream = [IO.File]::Create($png)
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
    [IO.File]::WriteAllText($invalid, 'invalid ABR')

    $window.Show()
    $timer = [Windows.Threading.DispatcherTimer]::new()
    $timer.Interval = [TimeSpan]::FromMilliseconds(25)
    $timer.Add_Tick({
        $options = $app.Windows | Where-Object { $_.IsVisible -and $null -ne $_.FindName('PngAccept') } | Select-Object -First 1
        if ($options) {
            $timer.Stop()
            $options.FindName('PngLuminance').IsChecked = $true
            $options.FindName('PngTrim').IsChecked = $true
            Send-Click $options.FindName('PngAccept')
        }
    })
    try {
        $timer.Start()
        $drop = Send-BrushDrag $root ([Windows.DragDrop]::PreviewDropEvent) @($sampleFile, $png, $invalid, $sampleFile)
        Assert-Test ($drop.Effects -eq 'Copy') 'mixed brush and PNG drop is accepted'
        Wait-Until { $window.FindName('OpenButton').IsEnabled -and @(Get-Entries).Count -eq 10 } 'both valid sources loaded'
        Assert-Test ($window.FindName('LibraryName').Text -eq '2 Dateien' -and
            $window.FindName('WarningsButton').Visibility -eq 'Visible') 'invalid file is reported while both valid files remain usable'
        $imported = @(Get-Entries)[-1]
        Assert-Test ($imported.SourcePath -eq $png -and $imported.Tip.Width -eq 1 -and $imported.Tip.Height -eq 1 -and
            $imported.Tip.Alpha[0] -eq 128 -and $null -eq $imported.Tip.Bgra) 'PNG import applies selected luminance mask and trims empty edges'
        $sourceButton = $window.FindName('SourceButton')
        Assert-Test ($sourceButton.Visibility -eq 'Visible' -and $sourceButton.ContextMenu.Items.Count -eq 3) 'source selector lists both files'
        $sourceButton.ContextMenu.Items[2].RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.MenuItem]::ClickEvent))
        Assert-Test (@(Get-Entries).Count -eq 1 -and @(Get-Entries)[0].SourcePath -eq $png) 'source selector filters the gallery'
        $search.Text = 'unmatched'
        Assert-Test (@(Get-Entries).Count -eq 0) 'search combines with source selector'
        $search.Clear()
        Send-Click $window.FindName('AddToPackButton')
        Assert-Test ($window.FindName('PackLabel').Text -eq 'Eigenes Pack (4)') 'tip keeps its source when added from a multi-file gallery'
        Write-Output 'OK: mixed multi-file drop, partial import, PNG mask and source filter.'

        $pack = [BrushViewer.Workbench].GetField('pack', $flags).GetValue($bench)
        $packType = [BrushViewer.Workbench].Assembly.GetType('BrushViewer.PackWindow')
        $editor = $packType.GetConstructors($flags)[0].Invoke(@($window, $pack))
        $packWindow = $packType.GetField('window', $flags).GetValue($editor)
        try {
            $items = $packWindow.FindName('PackItems')
            $items.SelectedIndex = 3
            $packWindow.FindName('PackItemName').Text = 'Eigene Lasur'
            Send-Click $packWindow.FindName('PackRenameButton')
            Send-Click $packWindow.FindName('PackMoveUp')
            Assert-Test ($items.Items[2].Name -eq 'Eigene Lasur' -and $imported.Name -eq 'Eigene-Pinselspitze' -and
                $packWindow.FindName('PackProjectSave').IsEnabled -and $packWindow.FindName('PackSheetButton').IsEnabled) 'pack UI renames and reorders independently of source and exposes project and preview actions'
            $packWindow.Show()
            $packWindow.UpdateLayout()
            Update-Ui
            $row = $items.ItemContainerGenerator.ContainerFromIndex(2)
            $presenter = Find-TileControl $row $items.Items[2] ([Windows.Controls.ContentPresenter])
            $hint = $items.ItemTemplate.FindName('PixelMatchHint', $presenter)
            Assert-Test ($hint.Visibility -eq 'Collapsed') 'a unique tip has no hint line'
            $entryCtor = [BrushViewer.BrushEntry].GetConstructor($flags, $null,
                [type[]]@([BrushViewer.BrushTip], [int], [int], [string], [bool], [string]), $null)
            $copy = $entryCtor.Invoke(@($imported.Tip, 0, 0, 'copy.png', $true, $null))
            $copyEntries = [BrushViewer.BrushEntry[]]@($copy)
            $null = $pack.GetType().GetMethod('Add', $flags).Invoke($pack, (,$copyEntries))
            Update-Ui
            Assert-Test ($hint.IsVisible -and $hint.Text -ceq "Pixelgleich mit $($copy.Name)") "row displays the matching name (visibility=$($hint.Visibility), text='$($hint.Text)', expected='Pixelgleich mit $($copy.Name)')"
            $items.SelectedIndex = $items.Items.Count - 1
            $packWindow.FindName('PackItemName').Text = 'Zweite Lasur'
            Send-Click $packWindow.FindName('PackRenameButton')
            Assert-Test ($hint.Text -ceq 'Pixelgleich mit Zweite Lasur') 'row follows the renamed peer'
            Send-Click $packWindow.FindName('PackRemoveButton')
            Assert-Test ($hint.Visibility -eq 'Collapsed') 'removing the peer hides the hint line'
            $choices = $packWindow.FindName('PackFormatButton').ContextMenu.Items
            $previousFormat = $choices | Where-Object IsChecked
            $ora = $choices[8]
            $ora.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.MenuItem]::ClickEvent))
            Assert-Test ($packWindow.FindName('PackFormatLabel').Text -like 'OpenRaster*' -and
                $packWindow.FindName('PackExportButton').IsEnabled) 'OpenRaster pack export is selectable'
            $previousFormat.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.MenuItem]::ClickEvent))
        } finally { $packWindow.Close() }
        Write-Output 'OK: pack editor rename, ordering, project and preview actions.'

        $clearLibrary = $window.FindName('ClearLibraryButton')
        $search.Text = 'Eigene-Pinselspitze'
        $imported.Marked = $true
        Assert-Test ($clearLibrary.IsVisible -and $clearLibrary.IsEnabled) 'clear library is available for an open collection'
        Send-Click $clearLibrary
        Assert-Test (@(Get-Entries).Count -eq 0 -and $window.Title -eq 'FX Brush Viewer' -and
            $window.FindName('LibraryWorkspace').Visibility -eq 'Collapsed' -and
            $window.FindName('DropZone').Visibility -eq 'Visible' -and $null -eq $preview.Source) 'clearing returns to the empty startup state'
        Assert-Test ($search.Text.Length -eq 0 -and $sourceButton.Visibility -eq 'Collapsed' -and
            $window.FindName('WarningsButton').Visibility -eq 'Collapsed' -and
            $window.FindName('MarkSummary').Visibility -eq 'Collapsed' -and
            !$window.FindName('ExportButton').IsEnabled -and
            $window.FindName('PackLabel').Text -eq 'Eigenes Pack (4)') 'clear resets library controls and keeps the separate pack'
        Wait-UiTask ($bench.OpenAsync($sampleFile))
        Assert-Test (@(Get-Entries).Count -eq 9 -and $clearLibrary.IsVisible -and
            $window.FindName('MarkSummary').Visibility -eq 'Collapsed') 'a new file can be opened immediately after clearing'
        Write-Output 'OK: clearing resets the workbench, preserves the pack, and allows a new import.'
    } finally {
        $timer.Stop()
        [IO.File]::Delete($png)
        [IO.File]::Delete($invalid)
    }
}

function Test-IncrementalImport {
    $laterOpen = Join-Path $appearanceDirectory 'Weitere Pinsel.abr'
    $laterDrop = Join-Path $appearanceDirectory 'Nachgezogene Pinsel.abr'
    [IO.File]::Copy($sampleFile, $laterOpen)
    [IO.File]::Copy($sampleFile, $laterDrop)
    try {
        $original = @(Get-Entries)[0]
        $original.Marked = $true
        $search.Text = $original.Name
        Wait-UiTask ($bench.OpenFilesAsync([string[]]@($laterOpen)))
        $matches = @(Get-Entries)
        Assert-Test ($matches.Count -eq 2 -and $search.Text -eq $original.Name -and
            [object]::ReferenceEquals($matches[0], $original) -and $original.Selected -and $original.Marked) 'opening a later ABR adds matching tips and preserves search, preview and mark'
        Assert-Test ($original.Caption.Contains([IO.Path]::GetFileName($sampleFile))) 'first source gains a visible label when another source joins'

        $search.Clear()
        $sourceButton = $window.FindName('SourceButton')
        $sourceButton.ContextMenu.Items[1].RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.MenuItem]::ClickEvent))
        Assert-Test (@(Get-Entries).Count -eq 9) 'filter isolates first source before dropping another file'
        $drop = Send-BrushDrag $root ([Windows.DragDrop]::PreviewDropEvent) @($laterDrop)
        Assert-Test ($drop.Effects -eq 'Copy') 'another ABR can be dropped on the populated workbench'
        Wait-Until { $window.FindName('OpenButton').IsEnabled -and @(Get-Entries).Count -eq 27 } 'three cumulative ABR sources'
        $all = @(Get-Entries)
        Assert-Test ($window.FindName('LibraryName').Text -eq '3 Dateien' -and
            $window.FindName('SourceLabel').Text -eq 'Alle Quellen' -and
            @($all | Select-Object -ExpandProperty SourcePath -Unique).Count -eq 3) 'a subsequent drop shows all three sources'
        Assert-Test ($original.Selected -and $original.Marked -and $window.FindName('PackLabel').Text -eq 'Eigenes Pack (1)') 'adding files preserves original selection and the separate pack'
        Wait-UiTask ($bench.OpenAsync($laterOpen))
        Assert-Test (@(Get-Entries).Count -eq 27 -and $window.FindName('StatusText').Text -match 'bereits in der Bibliothek') 'choosing an open ABR again does not duplicate its tips'
        Write-Output 'OK: sequential opening and dropping append ABR sources while preserving the original tips and marks.'
    } finally {
        [IO.File]::Delete($laterOpen)
        [IO.File]::Delete($laterDrop)
    }
}

function Test-AtelierTheme {
    $toggle = $window.FindName('ThemeToggle')
    $canvas = $window.FindName('PreviewCanvas')
    $marks = @(Get-Entries)
    Assert-Test (!$toggle.IsChecked) 'default Atelier theme'
    Assert-Test ($root.Background.Color.ToString() -eq '#FFF9F5ED') 'light palette reaches the visible canvas'
    Assert-Test ($null -ne $window.FindName('BrandIcon').Source) 'brand image uses the embedded Windows icon'

    Toggle-ExportMark $marks[1]
    $lightChecker = $canvas.Background
    Toggle-CheckBox $toggle
    Assert-Test ($toggle.IsChecked -and $root.Background.Color.ToString() -eq '#FF211C19') 'dark palette reaches the visible canvas'
    Assert-Test (![object]::ReferenceEquals($lightChecker, $canvas.Background)) 'transparency grid updates on theme change'
    $scopeMenu = $window.FindName('ScopeButton').ContextMenu
    Assert-Test ($scopeMenu.FindResource('Card').Color.ToString() -eq '#FF312824') 'popup uses the same dark Atelier palette'
    Assert-Test ($marks[0].Selected -and $marks[1].Marked -and $name.Text -eq $marks[0].Name) 'theme change preserves preview and export marks'
    Send-Click $window.FindName('ClearMarksButton')
    if ($DarkScreenshotPath) { Save-Screenshot $DarkScreenshotPath }

    $reopened = $constructor.Invoke($appearanceArguments)
    try { Assert-Test ($reopened.Window.FindName('ThemeToggle').IsChecked) 'dark preference is restored in a fresh window' }
    finally { $reopened.Window.Close() }

    Toggle-CheckBox $toggle
    Assert-Test (!$toggle.IsChecked -and $root.Background.Color.ToString() -eq '#FFF9F5ED') 'return to light mode'
    Assert-Test ([IO.File]::ReadAllText($appearancePath) -eq 'light') 'light preference replaces dark preference'
    Write-Output 'OK: Atelier light and dark palettes, state preservation and restored preference.'
}

function Test-Language {
    $item = $window.FindName('LanguageButton').ContextMenu.Items[1]
    $expectedPack = $window.FindName('PackLabel').Text -replace '^Eigenes Pack', 'My Pack'
    $entries = @(Get-Entries)
    $entries[0].Marked = $true
    $selectedBefore = $name.Text
    $item.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.MenuItem]::ClickEvent, $item))
    Update-Layout
    Assert-Test ([IO.File]::ReadAllText($languagePath) -eq 'en' -and
        $window.FindName('LanguageButton').Content -eq 'EN' -and $window.Language.IetfLanguageTag -eq 'en-US') 'English is active and saved'
    Assert-Test ($window.FindName('OpenButton').ToolTip -match '^Open one or more' -and
        $window.FindName('ClearLibraryButton').Content -eq 'Clear library' -and
        $window.FindName('CompareStrokesButton').Content -eq 'Compare strokes' -and
        $window.FindName('DropOpenButton').Content -eq 'Choose files' -and
        $window.FindName('SearchHint').Text -eq 'Search brushes' -and
        $window.FindName('CountText').Text -match 'brush tips$') 'English updates static and dynamic workbench labels'
    Assert-Test ($window.FindName('ScopeLabel').Text -eq 'Marked tips (1)' -and
        $window.FindName('ResolutionPresets').ContextMenu.Items[0].Header -eq 'Original size' -and
        $window.FindName('PackLabel').Text -eq $expectedPack -and
        [object]::ReferenceEquals(@(Get-Entries)[0], $entries[0]) -and $entries[0].Marked -and
        $name.Text -eq $selectedBefore) 'language switch preserves the gallery, mark, preview and pack'

    $theme = $window.FindName('ThemeToggle')
    Toggle-CheckBox $theme
    Assert-Test ($window.FindName('ClearLibraryButton').Content -eq 'Clear library') 'theme changes preserve English resources'
    Toggle-CheckBox $theme

    $assembly = [BrushViewer.Workbench].Assembly
    $pack = [BrushViewer.Workbench].GetField('pack', $flags).GetValue($bench)
    $packType = $assembly.GetType('BrushViewer.PackWindow')
    $editor = $packType.GetConstructors($flags)[0].Invoke(@($window, $pack))
    $packWindow = $packType.GetField('window', $flags).GetValue($editor)
    try {
        Assert-Test ($packWindow.Title -like 'My Brush Pack * FX Brush Viewer') 'English pack window title'
        Assert-Test ($packWindow.FindName('PackProjectSave').Content -eq 'Save project' -and
            $packWindow.FindName('PackSheetButton').Content -eq 'Export preview sheet') 'English pack file actions'
        Assert-Test ($packWindow.FindName('PackFormatLabel').Text -eq 'ZIP with PNG') 'English pack export format'
    } finally { $packWindow.Close() }

    $pngLabels = [Collections.Generic.List[string]]::new()
    $sample = [BrushViewer.BrushTip]::new()
    $sample.Name = 'Preview sample'
    $sample.Width = $sample.Height = 1
    $sample.Bgra = [byte[]]@(0, 0, 0, 255)
    $chooser = $assembly.GetType('BrushViewer.PngImportWindow').GetMethod('Choose', [Reflection.BindingFlags]'Static,NonPublic')
    $timer = [Windows.Threading.DispatcherTimer]::new()
    $timer.Interval = [TimeSpan]::FromMilliseconds(25)
    $timer.Add_Tick({
        $options = $app.Windows | Where-Object { $_.IsVisible -and $null -ne $_.FindName('PngAccept') } | Select-Object -First 1
        if ($options) {
            $timer.Stop()
            $pngLabels.Add($options.Title)
            $pngLabels.Add($options.FindName('PngLuminance').Content)
            Send-Click $options.FindName('PngAccept')
        }
    })
    try {
        $timer.Start()
        $null = $chooser.Invoke($null, @($window, $sample, 2))
        Assert-Test ($pngLabels.Count -eq 2 -and $pngLabels[0] -like 'PNG as a brush tip * FX Brush Viewer' -and
            $pngLabels[1] -eq 'Brightness as mask') 'PNG import uses English'
    } finally { $timer.Stop() }

    $abr = [IO.MemoryStream]::new([byte[]]@(0, 0, 0, 0))
    try {
        $message = ''
        try { $null = [BrushViewer.AbrReader]::Read($abr) } catch { $message = $_.Exception.GetBaseException().Message }
        Assert-Test ($message.StartsWith('Unknown ABR version')) 'parser errors use English too'
    } finally { $abr.Dispose() }

    $reopened = $constructor.Invoke($appearanceArguments)
    try {
        Assert-Test ($reopened.Window.FindName('LanguageButton').Content -eq 'EN' -and
            $reopened.Window.FindName('DropTitle').Text -eq 'Drop brush files here') 'a new workbench restores English'
    } finally { $reopened.Window.Close() }

    $german = $window.FindName('LanguageButton').ContextMenu.Items[0]
    $german.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.MenuItem]::ClickEvent, $german))
    Assert-Test ([IO.File]::ReadAllText($languagePath) -eq 'de' -and
        $window.FindName('ClearLibraryButton').Content -eq 'Bibliothek leeren') 'switching back restores German'
    Write-Output 'OK: live English and German workbench, pack and PNG import UI, localized parser error, saved language and preserved session state.'
}

function Test-ComparisonDetail($dialog, $button, $expectedEdge) {
    $result = @{ edge = 0 }
    $inspector = [Windows.Threading.DispatcherTimer]::new()
    $inspector.Interval = [TimeSpan]::FromMilliseconds(40)
    $inspector.Add_Tick({
        $detail = $dialog.OwnedWindows | Where-Object { $_ -is [BrushViewer.DetailWindow] } | Select-Object -First 1
        if (!$detail) { return }
        $inspector.Stop()
        try {
            $tip = $detail.GetType().GetField('tip', $flags).GetValue($detail)
            $result.edge = [Math]::Max($tip.Width, $tip.Height)
        } finally { $detail.Close() }
    })
    try { $inspector.Start(); Send-Click $button } finally { $inspector.Stop() }
    Assert-Test ($result.edge -eq $expectedEdge) 'detail shows the expected original or scaled pixel size'
}

function Test-ComparisonWindow {
    $entries = @(Get-Entries)
    foreach ($entry in $entries) { $entry.Marked = $false }
    $button = $window.FindName('CompareStrokesButton')
    $entries[0].Marked = $true
    Assert-Test (!$button.IsEnabled) 'one tip cannot start a pair comparison'
    $entries[1].Marked = $entries[2].Marked = $true
    Assert-Test (!$button.IsEnabled) 'three tips cannot start a pair comparison'
    $entries[2].Marked = $false
    $search.Text = $entries[0].Name
    Wait-Until { @(Get-Entries).Count -eq 1 } 'filter for the first marked tip'
    Assert-Test $button.IsEnabled 'two marked tips can be compared across a filter'
    $result = @{ done = $false; failure = $null }
    $timer = [Windows.Threading.DispatcherTimer]::new()
    $timer.Interval = [TimeSpan]::FromMilliseconds(40)
    $timer.Add_Tick({
        $dialog = $window.OwnedWindows | Where-Object { $_.IsVisible -and $_.FindName('Panes') } | Select-Object -First 1
        if (!$dialog) { return }
        $timer.Stop()
        try {
            $left, $right = $dialog.FindName('Panes').Children
            Assert-Test ($dialog.Title -ceq 'Strichvergleich' -and $left.FindName('TipName').Text -ceq $entries[0].Name -and
                $right.FindName('TipName').Text -ceq $entries[1].Name) 'both marked tips are named in the German dialog'
            $a = $left.FindName('Stroke')
            $b = $right.FindName('Stroke')
            Wait-Until { $a.Source -and $b.Source } 'both sample strokes'
            $firstA, $firstB = $a.Source, $b.Source
            $dialog.FindName('SizeSlider').Value = 72
            $dialog.FindName('SpacingSlider').Value = 115
            $dialog.FindName('OpacitySlider').Value = 0
            Wait-Until { ![object]::ReferenceEquals($a.Source, $firstA) -and ![object]::ReferenceEquals($b.Source, $firstB) } 'both resized strokes'
            foreach ($bitmap in @($a.Source, $b.Source)) {
                $alpha = [Windows.Media.Imaging.FormatConvertedBitmap]::new($bitmap, [Windows.Media.PixelFormats]::Pbgra32, $null, 0)
                $pixels = [byte[]]::new($alpha.PixelWidth * $alpha.PixelHeight * 4)
                $alpha.CopyPixels($pixels, $alpha.PixelWidth * 4, 0)
                Assert-Test ([Convert]::ToBase64String($pixels) -ceq [Convert]::ToBase64String([byte[]]::new($pixels.Length))) 'zero opacity hides the whole stroke'
            }
            Test-ComparisonDetail $dialog $left.FindName('Original') ([Math]::Max($entries[0].Tip.Width, $entries[0].Tip.Height))
            Test-ComparisonDetail $dialog $left.FindName('Target') 72
            $dialog.FindName('OpacitySlider').Value = 100
            Wait-Until { !$dialog.FindName('Status').Text } 'full stroke opacity'
            $surface = $right.FindName('Surface')
            $sample = $a.Source
            foreach ($event in @([Windows.UIElement]::MouseLeftButtonDownEvent, [Windows.UIElement]::MouseLeftButtonUpEvent)) {
                $mouseEvent = [Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice, 0, [Windows.Input.MouseButton]::Left)
                $mouseEvent.RoutedEvent = $event
                $surface.RaiseEvent($mouseEvent)
                Assert-Test $mouseEvent.Handled 'the second pane accepts pointer input'
            }
            Wait-Until { ![object]::ReferenceEquals($sample, $a.Source) } 'a new gesture in the second pane updates the first'
            $freehand = $a.Source
            Send-Click $dialog.FindName('Sample')
            Wait-Until { ![object]::ReferenceEquals($freehand, $a.Source) } 'restored sample path'
            $result.done = $true
        } catch { $result.failure = $_ } finally { $dialog.Close() }
    })
    try { $timer.Start(); Send-Click $button } finally { $timer.Stop(); $search.Clear() }
    if ($result.failure) { throw $result.failure }
    Assert-Test ($result.done -and $entries[0].Marked -and $entries[1].Marked) 'comparison preserves the marked pair'
    Write-Output 'OK: filtered pair comparison, shared controls, original and target detail, pointer input and sample reset.'
}

function Test-BatchExport {
    $fixtureNames = @('Laub klein', 'Korn', 'Laub', 'Moos', 'Laub')
    $workDir = Join-Path ([IO.Path]::GetTempPath()) ('BrushViewer-Selection-' + [Guid]::NewGuid().ToString('N'))
    $null = [IO.Directory]::CreateDirectory($workDir)
    $fixture = Join-Path $workDir 'Markierungen.gih'
    try {
        $stream = [IO.File]::Create($fixture)
        try {
            $header = [Text.Encoding]::ASCII.GetBytes("Auswahltest`n5 ncells:5 dim:1 rank0:5 sel0:incremental`n")
            $stream.Write($header, 0, $header.Length)
            for ($i = 0; $i -lt $fixtureNames.Count; $i++) {
                $tip = [BrushViewer.BrushTip]::new()
                $tip.Name = $fixtureNames[$i]
                $tip.Width = $tip.Height = 1
                $tip.Alpha = [byte[]]@(40 * ($i + 1))
                [BrushViewer.GimpBrushes]::WriteGbr($stream, $tip)
            }
        } finally { $stream.Dispose() }

        Send-Click $window.FindName('ClearLibraryButton')
        Wait-UiTask ($bench.OpenAsync($fixture))
        Update-Layout
        $frames = @(Get-Entries)
        $batchLabel = $window.FindName('ExportLabel')
        $batchButton = $window.FindName('ExportButton')
        $clear = $window.FindName('ClearMarksButton')
        $type = $bench.GetType()
        $options = $window.FindName('ScopeButton')
        $flags = [Reflection.BindingFlags]'NonPublic,Instance'
        $resolve = $type.GetMethod('GetBatchEntries', $flags)
        $export = $type.GetMethod('ExportBatchAsync', $flags)
        Assert-Test ($frames.Count -eq 5 -and $window.FindName('ScopeLabel').Text -eq 'Aktuelle Spitze (1)') 'single tip is the initial export scope'

        Toggle-ExportMark $frames[1]
        Toggle-ExportMark $frames[2]
        Send-Click $window.FindName('AddMarksToPackButton')
        Assert-Test ($window.FindName('PackLabel').Text -eq 'Eigenes Pack (3)') 'marked brushes from another file join the same pack'
        Assert-Test ($name.Text -eq $frames[0].Name -and $frames[0].Selected) 'marking leaves preview selection intact'
        Assert-Test (!$frames[4].Marked -and $frames[1].Marked -and $frames[2].Marked) 'identity of marked duplicate name'
        $sortItems = $type.GetField('sortItems', $flags).GetValue($bench)
        $sortItems[1].RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.MenuItem]::ClickEvent, $sortItems[1]))
        Update-Layout
        Assert-Test (@(Get-Entries)[0].Name -eq 'Korn' -and $frames[2].Marked) 'sorting preserves marks'

        $search.Text = 'Laub'
        Update-Layout
        Assert-Test (@(Get-Entries).Count -eq 3 -and $batchLabel.Text -match '\b2\b') 'marked export takes precedence over three hits'
        Assert-Test ($window.FindName('MarkSummary').Visibility -eq 'Visible' -and
            $window.FindName('MarkCountText').Text -match '\b1\b') 'hidden mark count is visible'
        $snapshots = @{}
        $expected = @{ Marked = @(1, 2); Visible = @(2, 4, 0); All = @(0, 1, 2, 3, 4) }
        foreach ($option in $options.ContextMenu.Items) {
            if ($option.Tag.ToString() -eq 'Current') { continue }
            $scope = $option.Tag.ToString()
            $snapshots[$scope] = $resolve.Invoke($bench, [object[]]@($option.Tag))
            Assert-Test ($option.IsEnabled -and $option.Visibility -eq 'Visible' -and
                $option.Header -match "\b$($expected[$scope].Count)\b") "menu count for $scope"
            Assert-Test (($snapshots[$scope].Index -join ',') -eq ($expected[$scope] -join ',')) "original positions and sort order for $scope"
        }
        Assert-Test ($snapshots.Count -eq 3) 'explicit choices for marks, hits and whole collection'
        $all = $options.ContextMenu.Items | Where-Object { $_.Tag.ToString() -eq 'All' }
        $all.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.MenuItem]::ClickEvent, $all))
        Update-Ui
        Assert-Test ($all.IsChecked -and $batchLabel.Text -match '\b5\b') 'explicit whole collection overrides marks and search'
        $marked = $options.ContextMenu.Items | Where-Object { $_.Tag.ToString() -eq 'Marked' }
        $marked.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.MenuItem]::ClickEvent, $marked))
        Update-Ui
        $search.Text = 'no-matching-brush'
        Update-Layout
        Assert-Test ($batchButton.IsEnabled -and $batchLabel.Text -match '\b2\b') 'hidden marks remain available with no hits'
        Send-Click $clear
        Assert-Test (!$frames[1].Marked -and !$frames[2].Marked) 'clear also removes hidden marks'
        Assert-Test (!$batchButton.IsEnabled) 'no-hit default export disabled'
        $search.Text = 'Laub'
        Update-Layout
        Assert-Test ($batchButton.IsEnabled -and $batchLabel.Text -match '\b3\b') 'filter-only default shows number of hits'

        # Model the chosen scope after the folder dialog. The snapshots must stay
        # valid when the user changes marks and the active search afterward.
        foreach ($scope in 'Marked', 'Visible', 'All') {
            $outDir = Join-Path $workDir $scope
            $null = [IO.Directory]::CreateDirectory($outDir)
            $exportArgs = [object[]]::new(4)
            $exportArgs[0] = $snapshots[$scope]
            $exportArgs[1] = [BrushViewer.BrushImageFormat]::Gbr
            $exportArgs[2] = $outDir.PSObject.BaseObject
            $expectedEdge = if ($scope -eq 'Visible') { 16 } else { 1 }
            $exportArgs[3] = if ($scope -eq 'Visible') { 16 } else { 0 }
            Wait-UiTask ($export.Invoke($bench, $exportArgs))
            Assert-Test ([IO.Directory]::GetFiles($outDir).Count -eq $expected[$scope].Count) "exact file count for $scope"
            foreach ($i in $expected[$scope]) {
                $filename = '{0:D3} - {1}.gbr' -f ($i + 1), $fixtureNames[$i]
                $path = Join-Path $outDir $filename
                Assert-Test ([IO.File]::Exists($path)) "$scope includes original GIH position $filename"
                $saved = [BrushViewer.BrushFiles]::Read($path).Brushes[0]
                Assert-Test ($saved.Name -ceq $fixtureNames[$i] -and $saved.Alpha[0] -eq 40 * ($i + 1)) "$scope brush content at $filename"
                Assert-Test ($saved.Width -eq $expectedEdge -and $saved.Height -eq $expectedEdge) "$scope export uses requested pixel size"
            }
        }

        $search.Clear()
        Update-Layout
        Toggle-ExportMark $frames[0]
        # Restore the normal sort so other optional input files are tested in source order.
        $sortItems[0].RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.MenuItem]::ClickEvent, $sortItems[0]))
        Wait-UiTask ($bench.StartAsync($sampleFile))
        Update-Layout
        Assert-Test (@(Get-Entries).Count -eq ($fixtureNames.Count + $demo.Count) -and $frames[0].Marked -and
            $window.FindName('ScopeLabel').Text -eq 'Markierte Spitzen (1)') 'marks and scope survive a later import'
        Send-Click $window.FindName('ClearLibraryButton')
        Wait-UiTask ($bench.StartAsync($sampleFile))
        $newFrames = @(Get-Entries)
        Assert-Test ($newFrames.Count -eq $demo.Count -and @($newFrames | Where-Object Marked).Count -eq 0 -and
            $window.FindName('ScopeLabel').Text -eq 'Aktuelle Spitze (1)' -and $window.FindName('MarkSummary').Visibility -ne 'Visible') 'marks and scope reset after clearing the library'
        Send-Click $window.FindName('AddToPackButton')
        Assert-Test ($window.FindName('PackLabel').Text -eq 'Eigenes Pack (3)') 'pack persists when reopening and does not duplicate a tip'
        Write-Output 'OK: independent preview and marks, filtering/sorting, and exact GIH files for marks, hits and whole-collection snapshots.'
    } finally {
        # Only the unique fixture folder created by this invocation can be removed.
        $resolved = (Resolve-Path -LiteralPath $workDir).ProviderPath
        $tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')
        if ([IO.Path]::GetDirectoryName($resolved) -ne $tempRoot -or $resolved -ne $workDir) { throw 'Unexpected selection test directory.' }
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}

function Send-Click([Windows.Controls.Primitives.ButtonBase] $button) {
    $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent, $button))
    Update-Ui
}

function Save-Screenshot([string] $Path) {
    Update-Layout
    $target = [Windows.Media.Imaging.RenderTargetBitmap]::new(
        [int]$root.ActualWidth, [int]$root.ActualHeight, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
    # A detached root has no window to paint behind its transparent regions.
    $visual = [Windows.Media.DrawingVisual]::new()
    $drawing = $visual.RenderOpen()
    $bounds = [Windows.Rect]::new(0, 0, $root.ActualWidth, $root.ActualHeight)
    try {
        $drawing.DrawRectangle($window.Background, $null, $bounds)
        $drawing.DrawRectangle([Windows.Media.VisualBrush]::new($root), $null, $bounds)
    } finally { $drawing.Close() }
    $target.Render($visual)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($target))
    $stream = [IO.File]::Create($Path)
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
    Write-Output "Rendered workbench: $Path"
}

$dispatcher = [Windows.Threading.Dispatcher]::CurrentDispatcher
$previous = [Threading.SynchronizationContext]::Current
$uiContext = [Windows.Threading.DispatcherSynchronizationContext]::new($dispatcher)
[Threading.SynchronizationContext]::SetSynchronizationContext($uiContext)
$app = [Windows.Application]::Current
if (-not $app) {
    $app = [Windows.Application]::new()
    $app.ShutdownMode = 'OnExplicitShutdown'
}

try {
    [void][IO.Directory]::CreateDirectory($appearanceDirectory)
    [IO.File]::WriteAllText($languagePath, 'de')
    $bench = $constructor.Invoke($appearanceArguments)
    $window = $bench.Window
    $root = $window.Content
    $gallery = $window.FindName('Gallery')
    $search = $window.FindName('SearchBox')
    $name = $window.FindName('TipName')
    $preview = $window.FindName('PreviewImage')
    Wait-UiTask ($bench.StartAsync($null))
    Update-Layout
    Test-StartupDropZone
    Update-Layout
    $demo = @(Get-Entries)
    Assert-Test ($demo.Count -eq 9) 'ABR test fixture displays all nine tips'
    Assert-Test ($name.Text -eq $demo[0].Name -and $demo[0].Selected) 'first tip is selected'
    Assert-Test ($null -ne $preview.Source) 'preview contains an image'
    Assert-Test ($window.FindName('CountText').Text -match "\b$($demo.Count)\b") 'gallery count matches'
    if ($ScreenshotPath -and !$BrushFile) { Save-Screenshot $ScreenshotPath }
    Test-AtelierTheme

    Send-Click $window.FindName('AddToPackButton')
    Send-Click $window.FindName('AddToPackButton')
    Assert-Test ($window.FindName('PackLabel').Text -eq 'Eigenes Pack (1)') 'selected tip can be collected once'
    $sizeField = $window.FindName('ResolutionInput')
    $sizeField.Text = '1024'
    Assert-Test ($window.FindName('ResolutionNote').Text -match '1024.*461' -and $window.FindName('ExportButton').IsEnabled) 'custom size previews the proportional resolution'
    $sizeField.Text = '16385'
    Assert-Test (!$window.FindName('ExportButton').IsEnabled) 'invalid resolution disables export'
    $sizeField.Clear()

    $second = $demo[1]
    $tile = Find-TileControl $gallery $second ([Windows.Controls.Button])
    Assert-Test ($null -ne $tile) 'second gallery button is realized'
    Send-Click $tile
    Assert-Test ($name.Text -eq $second.Name -and $second.Selected -and -not $demo[0].Selected) 'click changes selection'
    $search.Text = $second.Name
    Wait-Until { @(Get-Entries).Count -eq 1 } 'filter result'
    Assert-Test (@(Get-Entries)[0].Name -eq $second.Name) 'filter retains the named tip'
    $search.Text = 'unmatched-abr-4077'
    Wait-Until { @(Get-Entries).Count -eq 0 } 'empty search result'
    Assert-Test ($window.FindName('EmptyText').Visibility -eq 'Visible' -and $window.FindName('DropZone').Visibility -eq 'Collapsed') 'empty search result stays in the gallery'
    $search.Clear()
    Wait-Until { @(Get-Entries).Count -eq $demo.Count } 'cleared search result'

    $original = $preview.Source
    $stroke = $window.FindName('StrokeMode')
    $stroke.IsChecked = $true
    Send-Click $stroke
    Wait-Until { $null -ne $preview.Source -and -not [object]::ReferenceEquals($original, $preview.Source) } 'stroke preview'
    $note = $window.FindName('FormatNote')
    Assert-Test ($note.Text -match 'transparent') 'PNG indicates transparency'
    $jpeg = $window.FindName('FormatJpeg')
    $jpeg.IsChecked = $true
    Send-Click $jpeg
    Assert-Test ($note.Text -match 'wei') 'JPEG indicates white background'
    $gbr = $window.FindName('FormatGbr')
    $gbr.IsChecked = $true
    Assert-Test ($note.Text -match 'GIMP' -and $window.FindName('ExportButton').ToolTip -match 'GBR') 'GBR export selection'
    $webp = $window.FindName('FormatWebP')
    $webp.IsChecked = $true
    Assert-Test ($note.Text -match 'Verlustfrei' -and $window.FindName('ExportButton').ToolTip -match 'WebP') 'lossless WebP export selection'
    Assert-Test ($window.FindName('ExportButton').IsEnabled) 'export enabled'
    Write-Output "OK: imported ABR fixture ($($demo.Count) tips), selection, filtering, empty result, stroke preview and format controls."
    Test-IncrementalImport
    Test-BatchExport
    Test-MultiDropAndPng
    Test-Language
    Test-ComparisonWindow

    if ($BrushFile) {
        Send-Click $window.FindName('ClearLibraryButton')
        $library = [BrushViewer.BrushFiles]::Read($BrushFile)
        $expected = $library.Brushes
        Wait-UiTask ($bench.OpenAsync($BrushFile))
        Update-Layout
        $entries = @(Get-Entries)
        Assert-Test ($entries.Count -eq $expected.Count) 'file import displays all tips'
        if ($entries.Count) {
            Assert-Test ($entries[0].Name -eq $expected[0].Name -and $name.Text -eq $entries[0].Name) 'imported tip names'
            Wait-Until { $null -ne $preview.Source } 'imported preview'
        }
        $quickLook = $library.GetType().GetField('PreviewPaths', $flags).GetValue($library)
        if ($quickLook.Count) {
            $noteIndex = @($quickLook.Keys)[0]
            $state = @{ previewShown = $false }
            $clock = [Diagnostics.Stopwatch]::StartNew()
            $notesTimer = [Windows.Threading.DispatcherTimer]::new()
            $notesTimer.Interval = [TimeSpan]::FromMilliseconds(40)
            $notesTimer.Add_Tick({
                $dialog = $window.OwnedWindows | Where-Object { $_.IsVisible -and $_.FindName('Notes') } | Select-Object -First 1
                if (!$dialog) { return }
                $dialog.FindName('Notes').SelectedIndex = $noteIndex
                $state.previewShown = $null -ne $dialog.FindName('Preview').Source -and $dialog.FindName('PreviewArea').IsVisible
                if ($state.previewShown -or $clock.Elapsed.TotalSeconds -gt 8) { $notesTimer.Stop(); $dialog.Close() }
            })
            try { $notesTimer.Start(); Send-Click $window.FindName('WarningsButton') } finally { $notesTimer.Stop() }
            Assert-Test ($state.previewShown) 'QuickLook is displayed in import notes'
        }
        if ([IO.Path]::GetExtension($BrushFile) -eq '.gih') {
            for ($i = 0; $i -lt $entries.Length; $i++) {
                Assert-Test ($entries[$i].Name -eq $expected[$i].Name -and $entries[$i].ExportName -match '^\d{3,} - ') 'GIH frame sequence and export filename'
            }
        }
        if ($ScreenshotPath -and $entries.Count) {
            $window.FindName('TipMode').IsChecked = $true
            Wait-Until { $null -ne $preview.Source } 'imported tip preview'
            Update-Layout
            Save-Screenshot $ScreenshotPath
        }
        Write-Output "OK: $([IO.Path]::GetFileName($BrushFile)), $($entries.Count) displayed tips."
    }
}
finally {
    if ($window) { $window.Close() }
    [Threading.SynchronizationContext]::SetSynchronizationContext($previous)
    if ([IO.File]::Exists($appearancePath)) { [IO.File]::Delete($appearancePath) }
    if ([IO.File]::Exists($languagePath)) { [IO.File]::Delete($languagePath) }
    if ([IO.Directory]::Exists($appearanceDirectory)) { [IO.Directory]::Delete($appearanceDirectory) }
}
