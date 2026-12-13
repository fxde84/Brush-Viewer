param([string] $ScreenshotFolder)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, System.IO.Compression.FileSystem
$project = Split-Path -Parent $PSScriptRoot
$app = [Reflection.Assembly]::LoadFrom((Join-Path $project 'dist\FX Brush Viewer.exe'))
$static = [Reflection.BindingFlags]'Static,NonPublic'
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$planType = $app.GetType('BrushViewer.KritaPlan')
$create = $planType.GetMethod('Create', $static)
$save = $app.GetType('BrushViewer.KritaExport').GetMethod('Save', $static)
$source = Join-Path $PSScriptRoot 'conversion.abr'
$temp = Join-Path ([IO.Path]::GetTempPath()) ('FX-KritaExport-' + [guid]::NewGuid().ToString('N'))
$directory = [IO.Directory]::CreateDirectory($temp).FullName
$none = [Threading.CancellationToken]::None
$dispatcher = [Windows.Threading.Dispatcher]::CurrentDispatcher
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($dispatcher))
$ui = [Windows.Application]::new()
$ui.ShutdownMode = 'OnExplicitShutdown'

function Assert-Conversion($ok, $label) {
    if (!$ok) { throw "Conversion failed - $label" }
}

function Get-Plans($file) {
    $lib = [BrushViewer.AbrReader]::Read($file)
    return ,$create.Invoke($null, (,$lib.Presets))
}

function Save-Selection($selection, [string] $path, $bundle, $overwrite = $false, $token = $none) {
    $rows = [Array]::CreateInstance($planType, $selection.Count)
    for ($i = 0; $i -lt $rows.Length; $i++) { $rows[$i] = $selection[$i] }
    $save.Invoke($null, @($rows, $path, $bundle, $overwrite, $token))
}

function Assert-Rejected([scriptblock]$action, [type]$exception) {
    try { & $action } catch {
        if ($exception.IsInstanceOfType($_.Exception.GetBaseException())) { return }
        throw
    }
    throw "Expected $exception"
}

function Invoke-Click($control) {
    $control.GetType().GetMethod('OnClick', $flags).Invoke($control, @())
    $dispatcher.Invoke([Windows.Threading.DispatcherPriority]::ApplicationIdle, [Action]{})
}

try {
    $plans = Get-Plans $source
    $allowed = @($plans | Where-Object Available)
    Assert-Conversion ($plans.Length -eq 10 -and $allowed.Count -eq 9 -and !$plans[9].Available) 'missing primary'
    Assert-Conversion (!$plans[1].Limited -and $plans[6].Limited -and $plans[8].Limited) 'loss states'
    $fields = $planType.GetField('Fields', $flags)
    $loss = $fields.GetValue($plans[6])
    Assert-Conversion (@($loss | Where-Object Target -eq 'Nur Hauptspitze').Count -eq 2) 'texture and second tip'
    foreach ($case in 'ambiguous','procedural') {
        $blocked = Get-Plans (Join-Path $PSScriptRoot "$case.abr")
        Assert-Conversion (@($blocked | Where-Object Available).Count -eq 0) $case
    }
    $twins = Get-Plans (Join-Path $PSScriptRoot 'twins.abr')
    Assert-Conversion ($twins[0].Name -ne $twins[1].Name) 'duplicate names'
    $single = "$directory\test.kpp"
    $set = "$directory\test.bundle"
    Save-Selection @($plans[1]) $single $false
    Save-Selection $allowed $set $true
    $original = [BrushViewer.AbrReader]::Read($source).Presets[0].Resources[0].Tip
    foreach ($path in $single, $set) {
        $result = [BrushViewer.BrushFiles]::Read($path)
        $expected = if ($path -eq $single) { 1 } else { 9 }
        Assert-Conversion ($result.Presets.Count -eq $expected -and !$result.Warnings.Count) 'read back'
        foreach ($p in $result.Presets) {
            $mask = $p.Resources[0].Tip
            Assert-Conversion ($p.Preview -and $p.Resources.Count -eq 1 -and $mask.Width -eq 64 -and $mask.Height -eq 64) 'dimensions'
            Assert-Conversion ([Convert]::ToBase64String($mask.Alpha) -ceq [Convert]::ToBase64String($original.Alpha)) 'original alpha'
        }
    }
    Assert-Conversion (($result.Presets.Name -join '|') -ceq ($allowed.Name -join '|')) 'names and order'
    $archive = [IO.Compression.ZipFile]::OpenRead($set)
    try {
        Assert-Conversion (@($archive.Entries | Where-Object FullName -like 'brushes/*').Count -eq 1) 'shared mask'
        Assert-Conversion ($archive.GetEntry('META-INF/manifest.xml') -and $archive.GetEntry('meta.xml')) 'bundle metadata'
    } finally { $archive.Dispose() }
    # Inspect the PNG annotations directly. The FX import intentionally ignores these parameters.
    $reader = $app.GetType('BrushViewer.KritaPreset').GetMethod('Read',$static)
    $kpp = $reader.Invoke($null,(,[IO.File]::ReadAllBytes($single)))
    Assert-Conversion ($kpp.GetAttribute('embedded_resources') -eq '1' -and $kpp.SelectNodes('resources/resource').Count -eq 1) 'embedded GBR'
    $archive = [IO.Compression.ZipFile]::OpenRead($set)
    try {
        $spacings = '0.01','0.5','0.6','1','1','1','0.5','0.8','0.25'
        $index = 0
        foreach ($entry in $archive.Entries | Where-Object FullName -like 'paintoppresets/*.kpp') {
            $buffer = [IO.MemoryStream]::new()
            $inputStream = $entry.Open()
            try { $inputStream.CopyTo($buffer) } finally { $inputStream.Dispose() }
            $kpp = $reader.Invoke($null,(,$buffer.ToArray()))
            $buffer.Dispose()
            $brush = [xml]$kpp.SelectSingleNode('param[@name="brush_definition"]').InnerText
            Assert-Conversion ($brush.Brush.spacing -ceq $spacings[$index] -and $brush.Brush.useAutoSpacing -eq '0') 'manual spacing'
            Assert-Conversion ($archive.GetEntry('brushes/' + $brush.Brush.filename)) 'bundle reference'
            Assert-Conversion (($kpp.SelectSingleNode('param[@name="PressureSize"]').InnerText -eq 'true') -eq ($index -eq 3)) 'pressure size'
            Assert-Conversion (($kpp.SelectSingleNode('param[@name="PressureOpacity"]').InnerText -eq 'true') -eq ($index -eq 4)) 'pressure opacity'
            Assert-Conversion ($kpp.SelectSingleNode('param[@name="FlowUseCurve"]').InnerText -eq 'false') 'constant flow'
            Assert-Conversion (($kpp.SelectSingleNode('param[@name="OpacityUseCurve"]').InnerText -eq 'true') -eq ($index -eq 4)) 'opacity curve'
            Assert-Conversion (($kpp.SelectSingleNode('param[@name="SizeUseCurve"]').InnerText -eq 'true') -eq ($index -eq 3)) 'size curve'
            if ($index -eq 5) {
                Assert-Conversion ($brush.Brush.scale -eq '0.5' -and [math]::Abs([double]$brush.Brush.angle - [math]::PI/2) -lt 0.00001) 'scale and radians'
            }
            $index++
        }
        Assert-Conversion ($index -eq 9) 'bundle count'
    } finally { $archive.Dispose() }
    $hash = (Get-FileHash $single).Hash
    Assert-Rejected { Save-Selection $allowed $single $false $true } ([IO.InvalidDataException])
    Assert-Rejected { Save-Selection @($plans[9]) $single $false $true } ([IO.InvalidDataException])
    Assert-Rejected { Save-Selection @($plans[2]) $single $false } ([IO.IOException])
    Assert-Rejected { Save-Selection @($plans[2]) $single $false $true ([Threading.CancellationToken]::new($true)) } ([OperationCanceledException])
    Copy-Item -LiteralPath $source -Destination "$directory\changed.abr"
    $changed = Get-Plans "$directory\changed.abr"
    [IO.File]::AppendAllText("$directory\changed.abr", 'changed')
    Assert-Rejected { Save-Selection @($changed[1]) $single $false $true } ([IO.IOException])
    Assert-Conversion ((Get-FileHash $single).Hash -eq $hash -and !@(Get-ChildItem $directory -Filter '*.tmp').Count) 'safe write'
    Save-Selection @($plans[2]) $single $false $true
    Assert-Conversion ((Get-FileHash $single).Hash -ne $hash) 'confirmed replacement'

    $constructor = [BrushViewer.Workbench].GetConstructor($flags,$null,[type[]]@([string]),$null)
    $type = $app.GetType('BrushViewer.ConversionWindow')
    foreach ($lang in 'de','en') {
        foreach ($theme in 'light','dark') {
            [IO.File]::WriteAllText("$directory\language.txt",$lang)
            [IO.File]::WriteAllText("$directory\appearance.txt",$theme)
            $bench = $constructor.Invoke(@("$directory\appearance.txt"))
            $main = $bench.Window
            $main.Show()
            $load = $bench.OpenFilesAsync([string[]]@($source))
            $clock = [Diagnostics.Stopwatch]::StartNew()
            while (!$load.IsCompleted -and $clock.Elapsed.TotalSeconds -lt 12) {
                $dispatcher.Invoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,[Action]{})
            }
            Assert-Conversion ($load.IsCompleted -and !$load.IsFaulted) 'load'
            $view = $main.FindName('ProcreateHost').Content
            Assert-Conversion ($view.FindName('Convert').IsVisible) 'conversion action'
            $view.FindName('Search').Text = 'no such preset'
            Assert-Conversion (!$view.FindName('Convert').IsVisible) 'empty filter'
            $view.FindName('Search').Clear()
            $plans = Get-Plans $source
            $mixed = $type.GetConstructors($flags)[0].Invoke(@($main,$plans,-1,[Action[string]]{}))
            $mixedWindow = $type.GetField('window',$flags).GetValue($mixed)
            Assert-Conversion (!$mixedWindow.FindName('Save').IsEnabled -and !($plans | Where-Object Include)) 'no implicit selection for other formats'
            $longName = 'Brush' * 60
            $plans[1].GetType().GetProperty('Name').SetValue($plans[1],$longName)
            $nameField = $plans[1].GetType().GetField('Fields',$flags).GetValue($plans[1])[0]
            $nameField.GetType().GetProperty('Target').SetValue($nameField,$longName)
            $mixedWindow.Width = $mixedWindow.MinWidth
            $mixedWindow.Height = $mixedWindow.MinHeight
            $mixedWindow.Show()
            $mixedWindow.FindName('Rows').SelectedIndex = 1
            $mixedWindow.UpdateLayout()
            $firstRow = $mixedWindow.FindName('Details').ItemContainerGenerator.ContainerFromIndex(0)
            Assert-Conversion ($firstRow.ActualHeight -gt 0 -and $firstRow.ActualHeight -le 60 -and $firstRow.Content.Target -ceq $longName) 'long names stay within two lines'
            $mixedWindow.Close()
            $plans = Get-Plans $source
            $dialog = $type.GetConstructors($flags)[0].Invoke(@($main,$plans,1,[Action[string]]{}))
            $window = $type.GetField('window',$flags).GetValue($dialog)
            $window.Show()
            $window.UpdateLayout()
            Assert-Conversion ($window.FindResource('AtelierIsDark') -eq ($theme -eq 'dark')) 'theme'
            $expected = if ($lang -eq 'de') { 'Speichern…' } else { 'Save…' }
            $button = $window.FindName('Save')
            Assert-Conversion ($button.IsEnabled -and $button.Content -ceq $expected -and $window.FindName('Single').IsChecked) 'single preset'
            Invoke-Click $window.FindName('All')
            Assert-Conversion (!$button.IsEnabled -and $window.FindName('Bundle').IsChecked -and !$window.FindName('Single').IsEnabled) 'bundle'
            $losses = $window.FindName('Losses')
            Assert-Conversion ($losses.IsVisible -and $losses.Text -match '3' -and $losses.ToolTip -match 'Doppelpinsel|Dual brush') 'selection-wide losses'
            Assert-Conversion ($window.FindName('Cancel').IsCancel) 'Escape shortcut'
            $window.FindName('Rows').SelectedIndex = 9
            Invoke-Click $window.FindName('Accept')
            Assert-Conversion ($window.FindName('Rows').SelectedItem.Include -and $window.FindName('Rows').SelectedItem.Limited) 'confirmation focuses a selected partial preset'
            Invoke-Click $window.FindName('Accept')
            $window.FindName('Rows').SelectedIndex = 6
            Invoke-Click $window.FindName('Accept')
            Assert-Conversion ($button.IsEnabled -and $window.FindName('Details').Items.Count -ge 7) 'acknowledge'
            if ($ScreenshotFolder) {
                $image = [Windows.Media.Imaging.RenderTargetBitmap]::new([int]$window.ActualWidth,[int]$window.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32)
                $image.Render($window)
                $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
                $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($image))
                $file = [IO.File]::Create((Join-Path $ScreenshotFolder "$lang-$theme.png"))
                try { $encoder.Save($file) } finally { $file.Dispose() }
            }
            $window.Width = $window.MinWidth
            $window.Height = $window.MinHeight
            $window.UpdateLayout()
            Assert-Conversion ($window.FindName('Scroll').ViewportHeight -ge 80 -and $losses.IsVisible) 'minimum size'
            Invoke-Click $window.FindName('None')
            Assert-Conversion (!$button.IsEnabled -and !$window.FindName('Accept').IsChecked) 'reset'
            $window.Close()
            $main.Close()
            "OK $lang $theme"
        }
    }
    'OK Krita export, shared tips, safe writes and conversion dialog'
} finally {
    $ui.Shutdown()
    if ($directory -eq $temp -and $directory.StartsWith([IO.Path]::GetTempPath())) {
        Remove-Item -LiteralPath $directory -Recurse -Force
    }
}
