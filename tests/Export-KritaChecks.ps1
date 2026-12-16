# Export only the synthetic fixtures for a clean Krita resource profile.
param(
    [string] $Executable = "$PSScriptRoot\..\dist\FX Brush Viewer.exe",
    [string] $Destination = "$PSScriptRoot\..\dist\krita-checks"
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
$app = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Executable).Path)
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$type = $app.GetType('BrushViewer.KritaPlan')
$create = $type.GetMethod('Create', $flags)
$save = $app.GetType('BrushViewer.KritaExport').GetMethod('Save', $flags)
$folder = [IO.Directory]::CreateDirectory($Destination).FullName
$bundle = Join-Path $folder 'Controls.bundle'
$single = Join-Path $folder 'fxSingle.kpp'
if ((Test-Path -LiteralPath $bundle) -or (Test-Path -LiteralPath $single)) {
    throw 'Select an empty destination.'
}

$controls = @()
foreach ($name in 'conversion','computed','motion','paper','dual','paper-errors') {
    $lib = [BrushViewer.AbrReader]::Read((Join-Path $PSScriptRoot "$name.abr"))
    $plans = $create.Invoke($null, (,$lib.Presets))
    foreach ($plan in $plans) {
        if (!$plan.Available) { continue }
        if ($name -eq 'dual' -and $plan.Name -eq 'FXDualPaper') {
            $one = $plan
        } else {
            # Avoid duplicate names across fixture files without changing the ABR.
            $type.GetProperty('Name').SetValue($plan, "FX$name-$($plan.Name)")
            $controls += $plan
        }
    }
}
if ($controls.Count -ne 74 -or !$one) { throw 'Unexpected preset count.' }
function Write-KritaControls($plans, [string] $file, [bool] $isBundle) {
    $rows = [Array]::CreateInstance($type, $plans.Count)
    for ($i = 0; $i -lt $rows.Length; $i++) { $rows[$i] = $plans[$i] }
    $save.Invoke($null, @($rows, $file, $isBundle, $false, [Threading.CancellationToken]::None))
    Get-FileHash -LiteralPath $file
}
Write-KritaControls @($one) $single $false
Write-KritaControls $controls $bundle $true
