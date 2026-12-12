param([Parameter(Position = 0, ValueFromRemainingArguments = $true)][string[]] $BrushFile = @())

$ErrorActionPreference = 'Stop'
$framework = if ([Environment]::Is64BitOperatingSystem) { 'Framework64' } else { 'Framework' }
$compiler = Join-Path $env:WINDIR "Microsoft.NET\$framework\v4.0.30319\csc.exe"
$source = Join-Path (Split-Path -Parent $PSScriptRoot) 'src'
$readerFiles = @(Get-ChildItem -LiteralPath $source -Filter '*.cs' | ForEach-Object FullName)
$wpf = Join-Path (Split-Path $compiler) 'WPF'
$refs = @('/r:System.Xaml.dll,System.Windows.Forms.dll,System.Net.Http.dll,System.Drawing.dll,System.IO.Compression.dll,System.Runtime.Serialization.dll',
    "/r:$wpf\WindowsBase.dll","/r:$wpf\PresentationFramework.dll","/r:$wpf\PresentationCore.dll")
$testFile = Join-Path $PSScriptRoot 'TestAbr.cs'
$executable = Join-Path ([IO.Path]::GetTempPath()) ("TestAbr-" + [Guid]::NewGuid().ToString('N') + ".exe")
try {
    & $compiler /nologo /langversion:5 /main:TestAbr @refs /codepage:65001 /optimize+ "/out:$executable" $readerFiles $testFile
    if ($LASTEXITCODE -ne 0) { throw 'ABR-Tests konnten nicht kompiliert werden.' }
    & $executable @BrushFile
    if ($LASTEXITCODE -ne 0) { throw 'ABR-Tests fehlgeschlagen.' }
}
finally {
    if (Test-Path -LiteralPath $executable) { Remove-Item -LiteralPath $executable }
}
