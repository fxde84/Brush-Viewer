param(
    [string] $BrushFile,
    [string] $ScreenshotPath
)

$ErrorActionPreference = 'Stop'
if ([Threading.Thread]::CurrentThread.GetApartmentState() -ne 'STA') {
    throw 'Start this test in an STA process, e.g. powershell.exe -STA -File tests\Test-Workbench.ps1.'
}
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$project = Split-Path -Parent $PSScriptRoot
$executable = Join-Path $project 'dist\Brush Viewer.exe'
$null = [Reflection.Assembly]::LoadFrom($executable)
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
    Wait-Until { $task.IsCompleted } 'file import'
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

function Find-Tile([Windows.DependencyObject] $parent, [string] $name) {
    if ($parent -is [Windows.Controls.Button] -and $parent.DataContext.Name -eq $name) {
        return $parent
    }
    $count = [Windows.Media.VisualTreeHelper]::GetChildrenCount($parent)
    for ($i = 0; $i -lt $count; $i++) {
        $child = [Windows.Media.VisualTreeHelper]::GetChild($parent, $i)
        $found = Find-Tile $child $name
        if ($null -ne $found) { return $found }
    }
}

function Send-Click([Windows.Controls.Primitives.ButtonBase] $button) {
    $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent, $button))
    Update-Ui
}

function Save-Screenshot {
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
    $stream = [IO.File]::Create($ScreenshotPath)
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
    Write-Output "Rendered workbench: $ScreenshotPath"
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
    $bench = [BrushViewer.Workbench]::new()
    $window = $bench.Window
    $root = $window.Content
    $gallery = $window.FindName('Gallery')
    $search = $window.FindName('SearchBox')
    $name = $window.FindName('TipName')
    $preview = $window.FindName('PreviewImage')
    Wait-UiTask ($bench.StartAsync($null))
    Update-Layout
    $demo = @(Get-Entries)
    Assert-Test ($demo.Count -gt 1) 'demo gallery contains multiple tips'
    Assert-Test ($name.Text -eq $demo[0].Name -and $demo[0].Selected) 'first tip is selected'
    Assert-Test ($null -ne $preview.Source) 'preview contains an image'
    Assert-Test ($window.FindName('CountText').Text -match "\b$($demo.Count)\b") 'gallery count matches'
    if ($ScreenshotPath -and !$BrushFile) { Save-Screenshot }

    $second = $demo[1]
    $tile = Find-Tile $gallery $second.Name
    Assert-Test ($null -ne $tile) 'second gallery button is realized'
    Send-Click $tile
    Assert-Test ($name.Text -eq $second.Name -and $second.Selected -and -not $demo[0].Selected) 'click changes selection'
    $search.Text = $second.Name
    Wait-Until { @(Get-Entries).Count -eq 1 } 'filter result'
    Assert-Test (@(Get-Entries)[0].Name -eq $second.Name) 'filter retains the named tip'
    $search.Text = 'unmatched-abr-4077'
    Wait-Until { @(Get-Entries).Count -eq 0 } 'empty search result'
    Assert-Test ($window.FindName('EmptyText').Visibility -eq 'Visible') 'empty result message shown'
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
    Assert-Test ($note.Text -match 'GIMP' -and $window.FindName('BatchButton').ToolTip -match 'GBR') 'GBR export selection'
    $webp = $window.FindName('FormatWebP')
    $webp.IsChecked = $true
    Assert-Test ($note.Text -match 'Verlustfrei' -and $window.FindName('BatchButton').ToolTip -match 'WebP') 'lossless WebP export selection'
    Assert-Test ($window.FindName('SaveButton').IsEnabled -and $window.FindName('BatchButton').IsEnabled) 'exports enabled'
    Write-Output "OK: demo ($($demo.Count) tips), selection, filtering, empty result, stroke preview and format controls."

    if ($BrushFile) {
        $expected = [BrushViewer.BrushFiles]::Read($BrushFile).Brushes
        Wait-UiTask ($bench.OpenAsync($BrushFile))
        Update-Layout
        $entries = @(Get-Entries)
        Assert-Test ($entries.Count -eq $expected.Count -and $entries.Count -gt 0) 'file import displays all tips'
        Assert-Test ($entries[0].Name -eq $expected[0].Name -and $name.Text -eq $entries[0].Name) 'imported tip names'
        if ([IO.Path]::GetExtension($BrushFile) -eq '.gih') {
            for ($i = 0; $i -lt $entries.Length; $i++) {
                Assert-Test ($entries[$i].Name -eq $expected[$i].Name -and $entries[$i].ExportName -match '^\d{3,} - ') 'GIH frame sequence and export filename'
            }
        }
        Wait-Until { $null -ne $preview.Source } 'imported preview'
        if ($ScreenshotPath) {
            $window.FindName('TipMode').IsChecked = $true
            Wait-Until { $null -ne $preview.Source } 'imported tip preview'
            Update-Layout
            Save-Screenshot
        }
        Write-Output "OK: $([IO.Path]::GetFileName($BrushFile)), $($entries.Count) displayed tips."
    }
}
finally {
    if ($window) { $window.Close() }
    [Threading.SynchronizationContext]::SetSynchronizationContext($previous)
}
