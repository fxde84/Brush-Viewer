$ErrorActionPreference = 'Stop'

$frameworkRoot = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (-not (Test-Path -LiteralPath (Join-Path $frameworkRoot 'csc.exe'))) {
    $frameworkRoot = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
}
$compiler = Join-Path $frameworkRoot 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'Zum Erstellen wird das Windows .NET Framework 4.8 mit dem C#-Compiler benoetigt.'
}

$outputDir = Join-Path $PSScriptRoot 'dist'
$outputFile = Join-Path $outputDir 'FX Brush Viewer.exe'
$stagingDir = Join-Path ([IO.Path]::GetTempPath()) ('BrushViewer-Build-' + [Guid]::NewGuid().ToString('N'))
$stagingFile = Join-Path $stagingDir 'FX Brush Viewer.exe'

Push-Location -LiteralPath $PSScriptRoot
try {
    [void][IO.Directory]::CreateDirectory($stagingDir)
    $compileArgs = @(
        '/nologo', '/target:winexe', '/platform:anycpu', '/langversion:5',
        '/optimize+', '/warn:4', '/codepage:65001', '/main:BrushViewer.Program',
        "/out:$stagingFile",
        '/win32manifest:src\app.manifest', '/win32icon:assets\BrushViewer.ico',
        '/resource:assets\BrushViewer.ico,BrushViewer.Icon',
        '/resource:src\MainWindow.xaml,BrushViewer.MainWindow.xaml',
        '/resource:src\AboutWindow.xaml,BrushViewer.AboutWindow.xaml',
        '/resource:LICENSE,BrushViewer.License',
        '/resource:src\ConversionWindow.xaml,BrushViewer.ConversionWindow.xaml',
        '/resource:src\PresetView.xaml,BrushViewer.PresetView.xaml',
        '/resource:src\CatalogWindow.xaml,BrushViewer.CatalogWindow.xaml',
        '/resource:src\PackWindow.xaml,BrushViewer.PackWindow.xaml',
        '/resource:src\PngImportWindow.xaml,BrushViewer.PngImportWindow.xaml',
        '/resource:src\StrokeComparison.xaml,BrushViewer.StrokeComparison.xaml',
        '/resource:src\ImportNotes.xaml,BrushViewer.ImportNotes.xaml',
        '/reference:System.Xaml.dll', '/reference:System.Windows.Forms.dll',
        '/reference:System.Net.Http.dll', '/reference:System.Drawing.dll', '/reference:System.IO.Compression.dll', '/reference:System.Runtime.Serialization.dll',
        "/reference:$frameworkRoot\WPF\WindowsBase.dll",
        "/reference:$frameworkRoot\WPF\PresentationFramework.dll",
        "/reference:$frameworkRoot\WPF\PresentationCore.dll"
    )
    $sources = Get-ChildItem -LiteralPath 'src' -Filter '*.cs' | Sort-Object Name
    $compileArgs += @($sources | ForEach-Object { $_.FullName })
    & $compiler @compileArgs
    if ($LASTEXITCODE -ne 0) { throw "Der Compiler ist mit Fehlercode $LASTEXITCODE beendet worden." }

    [void][IO.Directory]::CreateDirectory($outputDir)
    Copy-Item -LiteralPath $stagingFile -Destination $outputFile -Force
    Write-Output $outputFile
}
finally {
    Pop-Location
    if ([IO.File]::Exists($stagingFile)) { [IO.File]::Delete($stagingFile) }
    if ([IO.Directory]::Exists($stagingDir)) { [IO.Directory]::Delete($stagingDir) }
}
