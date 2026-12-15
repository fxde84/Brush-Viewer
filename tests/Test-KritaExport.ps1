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

function Read-Dynamics($item) {
    $file = "$directory\motion.kpp"
    $null = Save-Selection @($item) $file $false $true
    $xml = $reader.Invoke($null,(,[IO.File]::ReadAllBytes($file)))
    $values = @{}
    foreach ($entry in $xml.SelectNodes('param')) { $values[$entry.GetAttribute('name')] = $entry.InnerText }
    Assert-Conversion ($values.PressureFlow -eq 'false' -and $values.FlowUseCurve -eq 'false') 'no flow pressure'
    return $values
}

function Test-Dynamics {
    $motion = Get-Plans (Join-Path $PSScriptRoot 'motion.abr')
    Assert-Conversion ($motion.Count -eq 15) 'motion controls'
    $m = foreach ($item in $motion) { Read-Dynamics $item }
    foreach ($index in 0,1,13) {
        $v = $m[$index]
        Assert-Conversion ($v.SizeUseCurve -eq 'false' -and $v.OpacityUseCurve -eq 'false' -and
            !$v.PressureRotation -and !$v.PressureScatter) 'off, zero or invalid settings'
    }
    Assert-Conversion ($fields.GetValue($motion[13]).Status -contains 'Nicht erkannt') 'invalid ranges reported'
    Assert-Conversion ($fields.GetValue($motion[14]).Status -contains 'Ausgelassen') 'unsupported angle control'
    Assert-Conversion (([xml]$m[2].SizeSensor).params.id -eq 'fuzzy' -and
        ([xml]$m[2].SizeSensor).params.curve -eq '0,0.8;1,1;' -and
        ([xml]$m[3].SizeSensor).params.curve -eq '0,0.25;1,1;') 'size jitter'
    Assert-Conversion (([xml]$m[4].RotationSensor).params.curve -eq '0,0.475;1,0.525;' -and
        ([xml]$m[5].RotationSensor).params.curve -eq '0,0.325;1,0.675;') 'centered rotation'
    Assert-Conversion ($m[6].ScatterValue -eq '0.15' -and $m[7].ScatterValue -eq '0.9' -and
        $m[7].'Scattering/AxisX' -eq 'false' -and $m[7].'Scattering/AxisY' -eq 'true' -and
        $m[8].'Scattering/AxisX' -eq 'true' -and $m[12].ScatterValue -eq '5') 'scatter axes and cap'
    Assert-Conversion (([xml]$m[9].SizeSensor).params.curve -eq '0,0.4;1,1;' -and
        $m[9].OpacityUseCurve -eq 'false' -and ([xml]$m[10].OpacitySensor).params.curve -eq '0,0.3;1,1;' -and
        $m[10].SizeUseCurve -eq 'false') 'independent pressure minima'
    $pair = ([xml]$m[11].SizeSensor).params.ChildSensor
    $floor = [System.Xml.XmlConvert]::ToDouble($pair[0].curve.Split(';')[0].Substring(2))
    Assert-Conversion ($pair[0].id -eq 'pressure' -and $pair[1].id -eq 'fuzzy' -and
        $pair[1].curve -eq '0,0.75;1,1;' -and [Math]::Abs($floor * 0.75 - 0.25) -lt 1e-10) 'combined size floor'
    $raster = Get-Plans (Join-Path $PSScriptRoot 'dynamics.abr')
    $v = Read-Dynamics $raster[0]
    Assert-Conversion ($v.PressureOpacity -eq 'true' -and $v.ScatterValue -eq '0.2' -and
        ([xml]$v.SizeSensor).params.id -eq 'sensorslist') 'sampled tip dynamics'
}

function Test-Dual {
    $items = Get-Plans (Join-Path $PSScriptRoot 'dual.abr')
    $bundle = "$directory\\dual.bundle"
    Save-Selection $items $bundle $true
    $loadPreset = $app.GetType('BrushViewer.KritaReader').GetMethod('Read',$static)
    $lib = $loadPreset.Invoke($null,@($bundle))
    Assert-Conversion ($lib.Presets.Count -eq 25 -and !$lib.Warnings.Count) 'dual bundle'
    $archive = [IO.Compression.ZipFile]::OpenRead($bundle)
    try {
        Assert-Conversion (@($archive.Entries | Where-Object FullName -like 'brushes/*.gbr').Count -eq 2) 'shared secondary resources'
    } finally { $archive.Dispose() }
    $m = foreach ($item in $items) { Read-Dynamics $item }
    $used = $planType.GetProperty('MaskBytes',$flags)
    $embedded = $planType.GetProperty('EmbeddedBytes',$flags)
    Assert-Conversion ($used.GetValue($items[13]) -eq 8192 -and $embedded.GetValue($items[13]) -eq 4096 -and
        $embedded.GetValue($items[12]) -eq 9216) 'per-use mask budget and single-file deduplication'
    $modes = 'multiply','darken','overlay','burn','linear_burn','hard_mix_photoshop','hard_mix_softer_photoshop'
    $prefix = 'MaskingBrush/Preset/'
    for ($i=0; $i -lt 7; $i++) {
        $v = $m[$i]
        Assert-Conversion ($v.'MaskingBrush/Enabled' -eq 'true' -and $v.PaintOpAction -eq '2' -and
            $v.'MaskingBrush/MaskingCompositeOp' -ceq $modes[$i] -and $v.'MaskingBrush/UseMasterSize' -eq 'true' -and
            $v.'MaskingBrush/MasterSizeCoeff' -eq '0.75' -and $v.brush_definition -ceq $m[7].brush_definition -and
            $v[$prefix+'FlowUseCurve'] -eq 'false' -and $v[$prefix+'OpacityUseCurve'] -eq 'false') "mask mode $i"
    }
    Assert-Conversion ($fields.GetValue($items[6]).Source -like '*linearHeight*' -and
        $fields.GetValue($items[6]).Target -like 'Ersatz *') 'explicit linear height approximation'
    foreach ($i in 7,8,22,23,24) {
        Assert-Conversion (!$m[$i].ContainsKey('MaskingBrush/Enabled')) 'no implicit mask'
        if ($i -ge 22) {
            Assert-Conversion ($fields.GetValue($items[$i]).Target -contains 'Nur Hauptspitze') 'missing mask fallback'
        }
    }
    Assert-Conversion ($m[9].'Texture/Pattern/Enabled' -eq 'true' -and
        $m[9][$prefix+'brush_definition'] -ceq $m[0][$prefix+'brush_definition'] -and
        $m[10].PressureOpacity -eq 'true' -and $m[10][$prefix+'PressureOpacity'] -eq 'false') 'paper and pressure'
    $shape = ([xml]$m[11][$prefix+'brush_definition']).Brush
    Assert-Conversion ($shape.type -eq 'auto_brush' -and $shape.MaskGenerator.ratio -eq '0.5' -and
        $shape.MaskGenerator.hfade -eq '0.4' -and [Math]::Abs([double]$shape.angle - [Math]::PI/6) -lt 1e-8) 'computed mask'
    foreach ($i in 12,13) {
        $null = Read-Dynamics $items[$i]
        $single = $loadPreset.Invoke($null,@("$directory\\motion.kpp"))
        $xml = $reader.Invoke($null,(,[IO.File]::ReadAllBytes("$directory\\motion.kpp")))
        Assert-Conversion ($xml.GetAttribute('embedded_resources') -eq $(if ($i -eq 12) {3} else {1}) -and
            !$single.Warnings.Count -and $single.Presets[0].Resources[-1].Embedded -and
            [Convert]::ToBase64String($single.Presets[0].Resources[-1].Tip.Alpha) -ceq
            [Convert]::ToBase64String($lib.Presets[$i].Resources[-1].Tip.Alpha)) 'shared or separate GBR and pattern'
    }
    Assert-Conversion ($m[14].'MaskingBrush/MasterSizeCoeff' -eq '0.375' -and
        [Math]::Abs([double]([xml]$m[15][$prefix+'brush_definition']).Brush.angle - [Math]::PI/2) -lt 1e-8 -and
        ([xml]$m[16][$prefix+'MirrorSensor']).params.id -eq 'fuzzy') 'relative size, rotation and flip'
    Assert-Conversion ($m[17][$prefix+'ScatterValue'] -eq '0.35' -and !$m[17].PressureScatter -and
        $m[17][$prefix+'Scattering/AxisX'] -eq 'false' -and $m[18][$prefix+'Scattering/AxisX'] -eq 'true' -and
        $m[21][$prefix+'ScatterValue'] -eq '5') 'independent scatter'
    foreach ($i in 19,20,21) {
        Assert-Conversion (([xml]$m[$i][$prefix+'brush_definition']).Brush.spacing -eq @('0.1','0.15','0.01')[$i-19]) 'count and spacing'
    }
}

function Test-Textures {
    $items = Get-Plans (Join-Path $PSScriptRoot 'paper.abr')
    $other = Get-Plans (Join-Path $PSScriptRoot 'paper-other.abr')
    $bundle = "$directory\paper.bundle"
    Save-Selection ($items + $other) $bundle $true
    $archive = [IO.Compression.ZipFile]::OpenRead($bundle)
    try {
        Assert-Conversion (@($archive.Entries | Where-Object FullName -like 'patterns/*.png').Count -eq 3) 'unique pattern resources across sources'
    } finally { $archive.Dispose() }
    $loadPreset = $app.GetType('BrushViewer.KritaReader').GetMethod('Read',$static)
    $lib = $loadPreset.Invoke($null,@($bundle))
    Assert-Conversion ($lib.Presets.Count -eq 15 -and !$lib.Warnings.Count) 'paper bundle'
    $first = $lib.Presets[1].Resources[-1].Tip
    Assert-Conversion ($first.Bgra[0] -eq 32 -and $lib.Presets[-1].Resources[-1].Tip.Bgra[0] -eq 224 -and
        [object]::ReferenceEquals($first,$lib.Presets[2].Resources[-1].Tip)) 'link by content and share decoded pattern'
    $modes = 0,0,0,0,0,0,0,14,15,7,6,4,1,10
    for ($i=0; $i -lt $items.Count; $i++) {
        $params = Read-Dynamics $items[$i]
        if ($i -eq 0) {
            Assert-Conversion (!$params.ContainsKey('Texture/Pattern/Enabled')) 'inactive texture'
            continue
        }
        Assert-Conversion ($params.'Texture/Pattern/Enabled' -eq 'true' -and
            $params.'Texture/Pattern/UseSoftTexturing' -eq 'true' -and
            $params.'Texture/Pattern/TexturingMode' -ceq [string]$modes[$i] -and
            ($params.'Texture/Pattern/Invert' -eq 'true') -eq ($i -eq 4)) 'texture mode and inversion'
        if ($i -eq 2) { Assert-Conversion ($params.'Texture/Pattern/Scale' -eq '2') 'texture scale' }
        if ($i -eq 3) { Assert-Conversion ($params.'Texture/Strength/Value' -eq '0.25') 'texture depth' }
        if ($i -eq 5) { Assert-Conversion ($params.'Texture/Strength/Value' -eq '0') 'zero depth' }
        $single = $loadPreset.Invoke($null,@("$directory\motion.kpp"))
        $paper = $single.Presets[0].Resources[-1]
        Assert-Conversion ($paper.Embedded -and $paper.Tip.Width -eq 16 -and
            [Convert]::ToBase64String($paper.Tip.Bgra) -ceq
            [Convert]::ToBase64String($lib.Presets[$i].Resources[-1].Tip.Bgra)) 'KPP and bundle pixels'
        if ($i -eq 6) { Assert-Conversion ($single.Brushes.Count -eq 2) 'GBR and PNG in one preset' }
    }
    $bad = Get-Plans (Join-Path $PSScriptRoot 'paper-errors.abr')
    foreach ($item in $bad[0..3]) {
        $params = Read-Dynamics $item
        Assert-Conversion ($item.Limited -and $fields.GetValue($item).Status -contains 'Ausgelassen' -and
            !$params.ContainsKey('Texture/Pattern/Enabled')) 'report omitted pattern'
    }
}

function Assert-Rejected([scriptblock]$action, [type]$exception) {
    try { & $action } catch {
        if ($exception.IsInstanceOfType($_.Exception.GetBaseException())) { return }
        throw
    }
    throw "Expected $exception"
}

function Save-Dialog($window, $name) {
    if (!$ScreenshotFolder) { return }
    $window.UpdateLayout()
    $image = [Windows.Media.Imaging.RenderTargetBitmap]::new([int]$window.ActualWidth,[int]$window.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $image.Render($window)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($image))
    $file = [IO.File]::Create((Join-Path $ScreenshotFolder $name))
    try { $encoder.Save($file) } finally { $file.Dispose() }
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
    $ambiguous = Get-Plans (Join-Path $PSScriptRoot 'ambiguous.abr')
    Assert-Conversion (!$ambiguous[0].Available) 'ambiguous sampled brush'
    $procedural = Get-Plans (Join-Path $PSScriptRoot 'procedural.abr')
    Assert-Conversion ($procedural[0].Available -and !$procedural[1].Available) 'computed vs missing mask'
    $autoSource = Join-Path $PSScriptRoot 'computed.abr'
    $auto = Get-Plans $autoSource
    $generated = @($auto | Where-Object Available)
    Assert-Conversion ($auto.Length -eq 12 -and $generated.Count -eq 7) 'computed limits'
    $autoSet = "$directory\computed.bundle"
    Save-Selection $generated $autoSet $true
    $reader = $app.GetType('BrushViewer.KritaPreset').GetMethod('Read',$static)
    Test-Dynamics
    Test-Textures
    Test-Dual
    $archive = [IO.Compression.ZipFile]::OpenRead($autoSet)
    try {
        Assert-Conversion (!($archive.Entries | Where-Object FullName -like 'brushes/*')) 'no synthetic GBR'
        $presets = @($archive.Entries | Where-Object FullName -like 'paintoppresets/*.kpp')
        Assert-Conversion ($presets.Count -eq 7) 'computed bundle'
        for ($i=0; $i -lt 7; $i++) {
            Assert-Conversion ($auto[$i].Available -and $auto[$i].Limited -and $auto[$i].Image) 'computed preview'
            $file = "$directory\computed$i.kpp"
            Save-Selection @($auto[$i]) $file $false
            $bytes = [IO.File]::ReadAllBytes($file)
            $stream = $presets[$i].Open()
            $copy = [IO.MemoryStream]::new()
            try { $stream.CopyTo($copy) } finally { $stream.Dispose(); $copy.Dispose() }
            Assert-Conversion ([Convert]::ToBase64String($bytes) -ceq [Convert]::ToBase64String($copy.ToArray())) 'same KPP in bundle'
            $xml = $reader.Invoke($null,(,$bytes))
            Assert-Conversion ($xml.GetAttribute('embedded_resources') -eq '0' -and !$xml.SelectSingleNode('resources')) 'self contained'
            $def = ([xml]$xml.SelectSingleNode('param[@name="brush_definition"]').InnerText).Brush
            $shape = $def.MaskGenerator
            Assert-Conversion ($def.type -eq 'auto_brush' -and !$def.filename -and $shape.type -eq 'circle' -and $shape.id -eq 'default') 'Krita auto brush'
            Assert-Conversion ($shape.diameter -eq @(64,64,64,64,64,64,32)[$i] -and $def.spacing -eq @('1.5','1.5','1.5','1.5','1.5','1.5','0.5')[$i]) 'native size and spacing'
            Assert-Conversion ($shape.ratio -eq @('1','1','1','0.5','0.5','0.5','1')[$i]) 'roundness'
            Assert-Conversion ($shape.hfade -eq @('1','0','0.4','1','1','1','1')[$i] -and $shape.hfade -eq $shape.vfade) 'hardness'
            Assert-Conversion ([math]::Abs([double]$def.angle - @(0,0,0,0,30,-30,0)[$i]*[math]::PI/180) -lt 0.00001) 'computed rotation'
            $back = [BrushViewer.BrushFiles]::Read($file)
            Assert-Conversion (!$back.Warnings.Count -and $back.Presets[0].Preview -and !$back.Presets[0].Resources[0].Tip) 'auto read back'
        }
    } finally { $archive.Dispose() }
    foreach ($row in $auto[7..11]) {
        Assert-Rejected { Save-Selection @($row) "$directory\blocked.kpp" $false } ([IO.InvalidDataException])
    }
    $mixedSet = "$directory\mixed.bundle"
    Save-Selection @($auto[0],$plans[1],$auto[3],$plans[2]) $mixedSet $true
    $mixedBack = [BrushViewer.BrushFiles]::Read($mixedSet)
    Assert-Conversion (!$mixedBack.Warnings.Count -and $mixedBack.Presets.Count -eq 4 -and $mixedBack.Presets[1].Resources[0].Tip) 'mixed bundle'
    $autoHash = (Get-FileHash $autoSet).Hash
    Assert-Rejected { Save-Selection $generated $autoSet $true $true ([Threading.CancellationToken]::new($true)) } ([OperationCanceledException])
    Assert-Conversion ((Get-FileHash $autoSet).Hash -eq $autoHash) 'computed cancellation'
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
            $load = $bench.OpenFilesAsync([string[]]@($source,(Join-Path $PSScriptRoot 'paper.abr')))
            $clock = [Diagnostics.Stopwatch]::StartNew()
            while (!$load.IsCompleted -and $clock.Elapsed.TotalSeconds -lt 12) {
                $dispatcher.Invoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,[Action]{})
            }
            Assert-Conversion ($load.IsCompleted -and !$load.IsFaulted) 'load'
            $view = $main.FindName('ProcreateHost').Content
            Assert-Conversion ($view.FindName('Convert').IsVisible) 'conversion action'
            $view.FindName('Search').Text = 'FXPaper'
            $main.UpdateLayout()
            $resources = $view.FindName('ResourcesList')
            Assert-Conversion ($resources.Items.Count -eq 2 -and $resources.Items[1].Embedded -and
                $resources.Items[1].Thumbnail.PixelWidth -eq 16) 'paper in preset view'
            $view.FindName('Search').Text = 'no such preset'
            Assert-Conversion (!$view.FindName('Convert').IsVisible) 'empty filter'
            $view.FindName('Search').Clear()
            $auto = Get-Plans $autoSource
            $computed = $type.GetConstructors($flags)[0].Invoke(@($main,$auto,4,[Action[string]]{}))
            $dialogWindow = $type.GetField('window',$flags).GetValue($computed)
            $dialogWindow.Show()
            $dialogWindow.UpdateLayout()
            $label = if ($lang -eq 'de') { 'Berechnete Krita-Spitze' } else { 'Krita auto brush' }
            Assert-Conversion ($dialogWindow.FindName('Details').Items[1].Target -ceq $label) 'localized generated shape'
            Assert-Conversion ($dialogWindow.FindName('Single').IsEnabled -and !$dialogWindow.FindName('Save').IsEnabled) 'confirm generated shape'
            Save-Dialog $dialogWindow "computed-$lang-$theme.png"
            Invoke-Click $dialogWindow.FindName('Accept')
            Assert-Conversion ($dialogWindow.FindName('Save').IsEnabled) 'computed save'
            Invoke-Click $dialogWindow.FindName('All')
            Assert-Conversion (!$dialogWindow.FindName('Save').IsEnabled -and $dialogWindow.FindName('Bundle').IsChecked) 'reconfirm computed set'
            $dialogWindow.Close()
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
            Save-Dialog $window "$lang-$theme.png"
            $window.Width = $window.MinWidth
            $window.Height = $window.MinHeight
            $window.UpdateLayout()
            Assert-Conversion ($window.FindName('Scroll').ViewportHeight -ge 80 -and $losses.IsVisible) 'minimum size'
            Invoke-Click $window.FindName('None')
            Assert-Conversion (!$button.IsEnabled -and !$window.FindName('Accept').IsChecked) 'reset'
            $window.Close()
            $papers = Get-Plans (Join-Path $PSScriptRoot 'paper.abr')
            $paperDialog = $type.GetConstructors($flags)[0].Invoke(@($main,$papers,1,[Action[string]]{}))
            $paperWindow = $type.GetField('window',$flags).GetValue($paperDialog)
            $paperWindow.Show()
            $paperWindow.UpdateLayout()
            $included = if ($lang -eq 'de') { 'Eingebettetes Muster' } else { 'Included pattern' }
            Assert-Conversion ($paperWindow.FindName('Details').Items.Target -contains $included) 'localized texture'
            $dispatcher.Invoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,[Action]{})
            $clock.Restart()
            while ($clock.ElapsedMilliseconds -lt 100 -and $ScreenshotFolder) {
                $dispatcher.Invoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,[Action]{})
                Start-Sleep -Milliseconds 10
            }
            Save-Dialog $paperWindow "paper-$lang-$theme.png"
            $paperWindow.Close()
            $duals = Get-Plans (Join-Path $PSScriptRoot 'dual.abr')
            $dualDialog = $type.GetConstructors($flags)[0].Invoke(@($main,$duals,9,[Action[string]]{}))
            $dualWindow = $type.GetField('window',$flags).GetValue($dualDialog)
            $dualWindow.Show()
            $dualWindow.UpdateLayout()
            $toggle = $dualWindow.FindName('UseMask')
            $label = if ($lang -eq 'de') { 'Zweite Spitze als Maske verwenden' } else { 'Use second tip as a mask' }
            Assert-Conversion ($toggle.IsVisible -and $toggle.IsChecked -and $toggle.Content -ceq $label) 'mask choice'
            $dispatcher.Invoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,[Action]{})
            $clock.Restart()
            while ($clock.ElapsedMilliseconds -lt 150 -and $ScreenshotFolder) {
                $dispatcher.Invoke([Windows.Threading.DispatcherPriority]::ApplicationIdle,[Action]{})
                Start-Sleep -Milliseconds 10
            }
            Save-Dialog $dualWindow "dual-$lang-$theme.png"
            Invoke-Click $dualWindow.FindName('Accept')
            Invoke-Click $toggle
            $v = Read-Dynamics $duals[9]
            Assert-Conversion (!$v.'MaskingBrush/Enabled' -and $v.'Texture/Pattern/Enabled' -eq 'true' -and
                !$dualWindow.FindName('Accept').IsChecked -and $duals[9].Include) 'optional primary with texture'
            Invoke-Click $toggle
            Assert-Conversion ((Read-Dynamics $duals[9]).'MaskingBrush/Enabled' -eq 'true') 'restore mask'
            $dualWindow.FindName('Rows').SelectedIndex = 22
            Assert-Conversion (!$toggle.IsVisible) 'unsupported mask'
            $dualWindow.Close()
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
