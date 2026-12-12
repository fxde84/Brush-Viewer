$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
Add-Type -ReferencedAssemblies System.dll,System.Net.Http.dll -TypeDefinition @'
using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

public sealed class AssetHandler : HttpMessageHandler
{
    public string Location;
    public byte[] Bytes;
    public int Calls;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        Calls++;
        if (Calls == 1)
        {
            var response = new HttpResponseMessage(HttpStatusCode.Redirect);
            response.Headers.Location = new Uri(Location);
            return Task.FromResult(response);
        }
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Bytes) });
    }
}
'@
$executable = Join-Path (Split-Path -Parent $PSScriptRoot) 'dist\FX Brush Viewer.exe'
$assembly = [Reflection.Assembly]::LoadFrom($executable)
$flags = [Reflection.BindingFlags]'NonPublic,Static'
$installer = $assembly.GetType('BrushViewer.PortableUpdate', $true)
$install = $installer.GetMethod('Install', $flags)
$restart = $installer.GetMethod('Restart', $flags)
$releaseType = $assembly.GetType('BrushViewer.ReleaseUpdate', $true)
$folder = [IO.Directory]::CreateDirectory((Join-Path ([IO.Path]::GetTempPath()) ('FX Update ' + [Guid]::NewGuid().ToString('N'))))
$path = [IO.Path]::Combine($folder.FullName, 'Renamed Viewer.exe')
$next = Join-Path $folder.FullName 'asset.exe'
$oldVersion = (Get-Item -LiteralPath $executable).VersionInfo.ProductVersion
$started = Join-Path $folder.FullName 'started'
$ready = Join-Path $folder.FullName 'ready'
$stop = Join-Path $folder.FullName 'stop'

function Assert-Update([bool] $ok, [string] $description) {
    if (-not $ok) { throw "Portable update failed: $description" }
}

function New-TestImage([string] $file, [string] $version, [string] $body, [string] $product = 'FX Brush Viewer') {
    $source = Join-Path $folder.FullName 'test.cs'
    [IO.File]::WriteAllText($source, @"
using System;
using System.IO;
using System.Reflection;
[assembly: AssemblyProduct("$product")]
[assembly: AssemblyInformationalVersion("$version")]
class TestProgram { static void Main() { $body } }
"@)
    & "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$file" $source
    if ($LASTEXITCODE) { throw 'Could not compile portable test executable' }
}

function Wait-Marker([string] $marker) {
    for ($i = 0; $i -lt 100; ++$i) {
        if (Test-Path -LiteralPath $marker) { return }
        Start-Sleep -Milliseconds 50
    }
    throw "Timeout waiting for $marker"
}

function Test-Download([string] $location, [byte[]] $bytes, [int] $requests, [bool] $success) {
    $handler = [AssetHandler]::new()
    $handler.Location = $location
    $handler.Bytes = $bytes
    $client = [Net.Http.HttpClient]::new($handler)
    try {
        $result = $installer.GetMethod('DownloadAsync',$flags).Invoke($null,@($release,[Threading.CancellationToken]::None,$client))
        $accepted = $false
        try { $null = $result.GetAwaiter().GetResult(); $accepted = $true }
        catch { if ($_.Exception.GetBaseException() -isnot [IO.InvalidDataException]) { throw } }
        Assert-Update ($accepted -eq $success -and $handler.Calls -eq $requests) 'redirect and download verification'
    }
    finally { $client.Dispose() }
}

function Assert-Rejected($candidate, [byte[]] $payload, [bool] $allowRestart = $false) {
    $failed = $false
    $script:attempted = $false
    $fail = [Action[string]]{ param($file) $script:attempted = $true; throw 'Restart refused' }
    try { $install.Invoke($null, @($candidate,$payload,$path,$fail)) }
    catch {
        if (-not $script:attempted -and $_.Exception.GetBaseException() -isnot [IO.InvalidDataException]) { throw }
        $failed = $true
    }
    Assert-Update $failed 'expected rejection'
    Assert-Update ($script:attempted -eq $allowRestart) 'only valid releases reach restart'
    Assert-Update ((Get-FileHash -LiteralPath $path).Hash -eq $original) 'restore original EXE'
    Assert-Update (-not (Get-ChildItem -LiteralPath $folder.FullName -Filter '*.tmp')) 'remove staging file'
}

try {
    New-TestImage $path $oldVersion 'File.WriteAllText("ready",""); for (int i=0; i<300 && !File.Exists("stop"); i++) System.Threading.Thread.Sleep(100);'
    New-TestImage $next '9.8.7' 'File.WriteAllText("started","");'
    $original = (Get-FileHash -LiteralPath $path).Hash
    $expected = (Get-FileHash -LiteralPath $next).Hash
    $data = [IO.File]::ReadAllBytes($next)
    $image = Start-Process -FilePath $path -WorkingDirectory $folder.FullName -PassThru -WindowStyle Hidden
    Wait-Marker $ready
    $release = [Activator]::CreateInstance($releaseType,@('v9.8.7',1,"sha256:$expected"))
    Assert-Update ($release.Download.AbsoluteUri -ceq 'https://github.com/fxde84/Brush-Viewer/releases/download/v9.8.7/FX-Brush-Viewer.exe') 'pinned release path'
    Test-Download 'https://release-assets.githubusercontent.com/asset' $data 2 $true
    Test-Download 'https://release-assets.githubusercontent.com/asset' ([byte[]]@(1,2,3)) 2 $false
    Test-Download 'http://release-assets.githubusercontent.com/asset' $data 1 $false
    Test-Download 'https://release-assets.githubusercontent.com.example.invalid/asset' $data 1 $false
    Assert-Rejected ([Activator]::CreateInstance($releaseType,@('v9.8.7',0,"sha256:$expected"))) $data
    Assert-Rejected ([Activator]::CreateInstance($releaseType,@('v9.8.7',1,'sha256:invalid'))) $data
    Assert-Rejected ([Activator]::CreateInstance($releaseType,@('v9.8.8',1,"sha256:$expected"))) $data
    Assert-Rejected $release ([byte[]]@(1,2,3))
    $wrongProduct = Join-Path $folder.FullName 'other.exe'
    New-TestImage $wrongProduct '9.8.7' 'return;' 'Another application'
    $wrongHash = (Get-FileHash -LiteralPath $wrongProduct).Hash
    Assert-Rejected ([Activator]::CreateInstance($releaseType,@('v9.8.7',1,"sha256:$wrongHash"))) ([IO.File]::ReadAllBytes($wrongProduct))
    Assert-Rejected $release $data $true
    $launch = [Delegate]::CreateDelegate([Action[string]],$restart)
    $install.Invoke($null,@($release,$data,$path,$launch))
    Wait-Marker $started
    Assert-Update (-not $image.HasExited) 'old image still running during replace'
    Assert-Update ((Get-FileHash -LiteralPath $path).Hash -eq $expected) 'installed hash'
    $backup = @(Get-ChildItem -LiteralPath $folder.FullName -Filter '*.bak')
    Assert-Update ($backup.Count -eq 1 -and (Get-FileHash -LiteralPath $backup[0].FullName).Hash -eq $original) 'original backup'
    Write-Output 'OK portable update, version and digest checks, rollback, backup and restart'
}
finally {
    [IO.File]::WriteAllText($stop,'')
    if ($image) { [void]$image.WaitForExit(5000); $image.Dispose() }
    $folder.Delete($true)
}
