$ErrorActionPreference = 'Stop'
if ([Threading.Thread]::CurrentThread.GetApartmentState() -ne 'STA') {
    throw 'Start this test in an STA process, e.g. powershell.exe -STA -File tests\Test-Update.ps1.'
}
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase, System.Net.Http
Add-Type -ReferencedAssemblies System.dll, System.Net.Http.dll -TypeDefinition @'
using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

public sealed class ReleaseTestHandler : HttpMessageHandler
{
    private readonly TaskCompletionSource<Func<HttpResponseMessage>> response = new TaskCompletionSource<Func<HttpResponseMessage>>();
    private int calls;
    public int Calls { get { return Volatile.Read(ref calls); } }
    public Uri RequestUri { get; private set; }
    public string RequestMethod { get; private set; }
    public Uri OpenedPage { get; private set; }
    public Action<Uri> Browser { get { return page => OpenedPage = page; } }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        RequestUri = request.RequestUri;
        RequestMethod = request.Method.Method;
        Interlocked.Increment(ref calls);
        using (token.Register(() => response.TrySetCanceled()))
            return (await response.Task.ConfigureAwait(false))();
    }

    public void Reply(int status, string body)
    {
        response.SetResult(() => new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(body) });
    }

    public void GoOffline()
    {
        response.SetException(new HttpRequestException("Simulated network failure"));
    }
}
'@

$executable = Join-Path (Split-Path -Parent $PSScriptRoot) 'dist\FX Brush Viewer.exe'
$assembly = [Reflection.Assembly]::LoadFrom($executable)
$flags = [Reflection.BindingFlags]'NonPublic,Instance'
$checkerType = $assembly.GetType('BrushViewer.ReleaseUpdateChecker', $true)
$checkerCtor = $checkerType.GetConstructor($flags, $null, [type[]]@([Net.Http.HttpClient], [string]), $null)
$workbenchCtor = [BrushViewer.Workbench].GetConstructor($flags, $null, [type[]]@([string], $checkerType, [Action[Uri]]), $null)
$pending = [BrushViewer.Workbench].GetField('updateCheckCancel', $flags)
$directory = [IO.Directory]::CreateDirectory((Join-Path ([IO.Path]::GetTempPath()) ('FXBrushViewer-Update-' + [Guid]::NewGuid().ToString('N'))))
$appearancePath = Join-Path $directory.FullName 'appearance.txt'
$languagePath = Join-Path $directory.FullName 'language.txt'
$dispatcher = [Windows.Threading.Dispatcher]::CurrentDispatcher
$previous = [Threading.SynchronizationContext]::Current
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($dispatcher))

function Assert-Test([bool] $result, [string] $description) {
    if (-not $result) { throw "Update test failed: $description" }
}

function Update-Ui {
    $dispatcher.Invoke([Windows.Threading.DispatcherPriority]::ApplicationIdle, [Action]{})
}

function Wait-Until([scriptblock] $condition, [string] $description) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do {
        Update-Ui
        if (& $condition) { return }
        Start-Sleep -Milliseconds 10
    } while ($clock.Elapsed.TotalSeconds -lt 10)
    throw "Timeout waiting for $description"
}

function Assert-StartupUsable {
    Assert-Test ($window.IsLoaded -and $window.FindName('DropZone').IsVisible -and $window.FindName('DropOpenButton').IsEnabled) "$name leaves the drop zone usable"
    Assert-Test ($banner.Visibility -eq 'Collapsed') "$name has no update banner"
    Assert-Test ($window.FindName('StatusText').Text -ceq $ready) "$name leaves the startup status unchanged"
}

function Assert-Banner([string] $expectedLanguage) {
    Assert-Test ($banner.IsVisible) "$expectedLanguage update banner is visible"
    $version = $window.FindName('UpdateVersion').Text
    if ($expectedLanguage -eq 'de') {
        Assert-Test ($version -ceq "Version $expectedVersion ist verf$([char]0xFC)gbar.") 'German version message'
        Assert-Test ($open.Content -ceq "Download $([char]0xF6)ffnen") 'German download button'
        Assert-Test ($later.Content -ceq "Sp$([char]0xE4)ter") 'German later button'
    }
    else {
        Assert-Test ($version -ceq "Version $expectedVersion is available.") 'English version message'
        Assert-Test ($open.Content -ceq 'Open download') 'English download button'
        Assert-Test ($later.Content -ceq 'Later') 'English later button'
    }
}

function Invoke-Click($control, $clickEvent = [Windows.Controls.Primitives.ButtonBase]::ClickEvent) {
    $control.RaiseEvent([Windows.RoutedEventArgs]::new($clickEvent, $control))
    Update-Ui
}

function Test-About {
    $about = $window.FindName('AboutButton')
    $version = (Get-Item -LiteralPath $executable).VersionInfo.ProductVersion
    Assert-Test ($about.IsVisible -and $window.FindName('RunningVersion').Text -eq "v$version") 'version in the status bar'
    $timer = [Windows.Threading.DispatcherTimer]::new()
    $timer.Interval = [TimeSpan]::FromMilliseconds(60)
    $script:dialogError = $null
    $timer.Add_Tick({
        $timer.Stop()
        $dialog = $window.OwnedWindows[0]
        try {
            $english = $language -eq 'en'
            $title = if ($english) { 'About FX Brush Viewer' } else { "$([char]0xdc)ber FX Brush Viewer" }
            Assert-Test ($dialog.Title -ceq $title) 'localized dialog title'
            Assert-Test ($dialog.FindName('Current').Text -ceq $version) 'running version'
            $history = $dialog.FindName('History').Children
            Assert-Test ($history.Count -ge 30 -and $history[0].Text -ceq "v$version" -and
                $history[2].Text -ceq 'v0.13.0' -and $history[4].Text -ceq 'v0.12.0' -and $history[6].Text -ceq 'v0.11.0' -and $history[8].Text -ceq 'v0.10.0' -and $history[10].Text -ceq 'v0.9.0' -and $history[12].Text -ceq 'v0.8.0' -and
                $history[14].Text -ceq 'v0.7.0' -and $history[16].Text -ceq 'v0.6.0') 'offline release history'
            Assert-Test ($history[1].Text -match 'Photoshop.*Krita' -and
                $history[1].Text -match $(if ($english) { 'dual brushes.*mask' } else { 'Doppelpinsel.*Maske' })) 'localized dual brush notes'
            Assert-Test ($history[3].Text -match 'Photoshop.*PNG.*Krita' -and
                $history[3].Text -match $(if ($english) { 'textures' } else { 'Texturen' })) 'localized texture notes'
            Assert-Test ($history[5].Text -match 'Krita' -and
                $history[5].Text -match $(if ($english) { 'scatter.*pressure' } else { 'Streuung.*Stiftdruck' })) 'localized dynamics notes'
            Assert-Test ($history[7].Text -match 'ABR.*Esc' -and
                $history[7].Text -match $(if ($english) { 'browse' } else { 'Pinselspitzen' })) 'localized large ABR notes'
            Assert-Test ($history[9].Text -match 'Photoshop.*Krita' -and
                $history[9].Text -match $(if ($english) { 'elliptical' } else { 'elliptische' })) 'localized computed tips'
            Assert-Test ($history[11].Text -match 'Photoshop.*Krita' -and
                $history[11].Text -match $(if ($english) { 'limitations' } else { "Einschr$([char]0xE4)nkungen" })) 'localized conversion notes'
            Assert-Test ($history[13].Text -match 'Clip Studio Paint.*Krita.*Photoshop' -and
                $history[13].Text -match $(if ($english) { 'share a mask' } else { 'derselben Maske' })) 'localized preset notes'
            Assert-Test ($history[15].Text -match $(if ($english) { 'favorites' } else { 'Favoriten' })) 'localized library notes'
            $pattern = if ($english) { 'Compare two' } else { 'Vergleiche zwei' }
            Assert-Test ($history[17].Text -match $pattern) 'localized notes'
            $check = $dialog.FindName('Check')
            Assert-Test ($check.IsEnabled -and $handler.Calls -eq 1) 'reuse startup result'
            if ($name -eq 'same release') {
                Assert-Test ($dialog.FindName('UpdateState').Text -match 'keine neuere stabile Version') 'up to date'
            }
            if ($name -eq 'older release') {
                Assert-Test ($dialog.FindName('UpdateState').Text -match 'newer than') 'development version ahead'
            }
            Assert-Test ($dialog.FindName('Install').IsVisible -eq ($name -eq 'verified asset')) 'install only for verified new releases'
            if ($name -eq 'offline') {
                Assert-Test ($dialog.FindName('UpdateState').Text -match 'fehlgeschlagen') 'offline message'
            } else {
                Assert-Test ($dialog.FindName('Latest').Text -ceq '0.5.10') 'latest stable version'
            }
            Invoke-Click $check
            Wait-Until { $check.IsEnabled -and $handler.Calls -eq 2 } 'manual version check'
            Invoke-Click $dialog.FindName('Repository')
            Assert-Test ($handler.OpenedPage.AbsoluteUri -ceq 'https://github.com/fxde84/Brush-Viewer') 'repository link'
            Invoke-Click $dialog.FindName('Releases')
            Assert-Test ($handler.OpenedPage.AbsoluteUri -ceq 'https://github.com/fxde84/Brush-Viewer/releases') 'history link'
        }
        catch { $script:dialogError = $_ }
        finally { $dialog.Close() }
    })
    $timer.Start()
    if ($name -eq 'verified asset') { Invoke-Click $window.FindName('ViewUpdateButton') }
    else { Invoke-Click $about }
    if ($script:dialogError) { throw $script:dialogError }
}

function Test-VersionOrder([string] $installed, [string] $tag, [string] $expected) {
    $handler = [ReleaseTestHandler]::new()
    $client = [Net.Http.HttpClient]::new($handler)
    try {
        $checker = $checkerCtor.Invoke([object[]]@($client, $installed))
        $handler.Reply(200, (@{tag_name=$tag; draft=$false; prerelease=$false} | ConvertTo-Json))
        $task = $checkerType.GetMethod('GetLatestAsync', $flags).Invoke($checker, @([Threading.CancellationToken]::None))
        $result = $task.GetAwaiter().GetResult()
        $actual = if (!$result) { 'invalid' } elseif ($result.IsNewer) { 'newer' } elseif ($result.IsOlder) { 'older' } else { 'same' }
        Assert-Test ($actual -eq $expected) "$installed -> $tag expected $expected, got $actual"
    }
    finally { $client.Dispose() }
}

function Test-Startup([string] $name, [string] $runningVersion, [string] $language, [scriptblock] $reply, [string] $expectedVersion) {
    [IO.File]::WriteAllText($languagePath, $language)
    $handler = [ReleaseTestHandler]::new()
    $client = [Net.Http.HttpClient]::new($handler)
    if ($name -eq 'request timeout') { $client.Timeout = [TimeSpan]::FromSeconds(2) }
    $window = $null
    try {
        $ready = if ($language -eq 'de') { 'Bereit' } else { 'Ready' }
        $checker = $checkerCtor.Invoke([object[]]@($client, $runningVersion.PSObject.BaseObject))
        $workbench = $workbenchCtor.Invoke([object[]]@($appearancePath.PSObject.BaseObject, $checker, $handler.Browser))
        $window = $workbench.Window
        $banner = $window.FindName('UpdateBanner')
        $open = $window.FindName('OpenUpdateButton')
        $later = $window.FindName('LaterUpdateButton')
        $window.Show()
        Wait-Until { $handler.Calls -eq 1 } "$name starting the background request"
        Assert-StartupUsable
        Assert-Test ($handler.RequestMethod -eq 'GET' -and
            $handler.RequestUri.AbsoluteUri -ceq 'https://api.github.com/repos/fxde84/Brush-Viewer/releases/latest') 'official GitHub releases endpoint'

        & $reply $handler
        Wait-Until { $null -eq $pending.GetValue($workbench) } "$name completing the background check"
        if ($expectedVersion) {
            Assert-Banner $language
            if ($language -eq 'de') {
                $languageMenu = $window.FindName('LanguageButton').ContextMenu
                Invoke-Click $languageMenu.Items[1] ([Windows.Controls.MenuItem]::ClickEvent)
                Assert-Banner 'en'
                Invoke-Click $languageMenu.Items[0] ([Windows.Controls.MenuItem]::ClickEvent)
                Assert-Banner 'de'
                Invoke-Click $later
                Assert-Test (-not $banner.IsVisible -and $null -eq $handler.OpenedPage) 'Later hides the banner without opening the browser'
                $window.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.FrameworkElement]::LoadedEvent))
                Update-Ui
                Assert-Test ($handler.Calls -eq 1 -and -not $banner.IsVisible) 'Later lasts for the session'
            }
            else {
                Invoke-Click $open
                Assert-Test ($handler.OpenedPage.AbsoluteUri -ceq "https://github.com/fxde84/Brush-Viewer/releases/tag/v$expectedVersion") 'Download opens the official page for exactly the reported release'
            }
        }
        else { Assert-StartupUsable }
        if ($name -in @('same release','older release','offline','verified asset','stable release after the running development build, English and Download')) {
            Test-About
        }

        Write-Output "OK $name"
    }
    finally {
        if ($null -ne $window) { $window.Close() }
        $client.Dispose()
        Update-Ui
    }
}

try {
    $info = (Get-Item -LiteralPath $executable).VersionInfo
    $manifest = [xml](Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '..\src\app.manifest'))
    Assert-Test ($info.ProductVersion -ceq '0.14.0' -and $info.FileVersion -ceq '0.14.0.0' -and
        $assembly.GetName().Version.ToString() -ceq $info.FileVersion -and
        $manifest.assembly.assemblyIdentity.version -ceq $info.FileVersion) 'release metadata and manifest'
    Test-VersionOrder '0.7.0' 'v0.8.0' newer
    Test-VersionOrder '0.8.0' 'v0.8.0' same
    Test-VersionOrder '0.8.0' 'v0.8.1' newer
    Test-VersionOrder '0.8.0' 'v0.9.0' newer
    Test-VersionOrder '0.9.0' 'v0.8.0' older
    Test-VersionOrder '0.9.0' 'v0.9.0' same
    Test-VersionOrder '0.9.0' 'v0.9.1' newer
    Test-VersionOrder '0.9.0' 'v0.10.0' newer
    Test-VersionOrder '0.10.0' 'v0.9.0' older
    Test-VersionOrder '0.10.0' 'v0.10.0' same
    Test-VersionOrder '0.10.0' 'v0.10.1' newer
    Test-VersionOrder '0.10.0' 'v0.11.0' newer
    Test-VersionOrder '0.11.0' 'v0.10.0' older
    Test-VersionOrder '0.11.0' 'v0.11.0' same
    Test-VersionOrder '0.11.0' 'v0.11.1' newer
    Test-VersionOrder '0.11.0' 'v0.12.0' newer
    Test-VersionOrder '0.12.0' 'v0.11.0' older
    Test-VersionOrder '0.12.0' 'v0.12.0' same
    Test-VersionOrder '0.12.0' 'v0.12.1' newer
    Test-VersionOrder '0.12.0' 'v0.13.0' newer
    Test-VersionOrder '0.13.0' 'v0.12.0' older
    Test-VersionOrder '0.13.0' 'v0.13.0' same
    Test-VersionOrder '0.13.0' 'v0.13.1' newer
    Test-VersionOrder '0.13.0' 'v0.14.0' newer
    Test-VersionOrder '0.14.0' 'v0.13.0' older
    Test-VersionOrder '0.14.0' 'v0.14.0' same
    Test-VersionOrder '0.14.0' 'v0.14.1' newer
    Test-VersionOrder '0.14.0' 'v0.15.0' newer
    Test-VersionOrder '0.19.0' 'v0.20.0' newer
    Test-VersionOrder '0.99.0' 'v1.0.0' newer
    Test-VersionOrder '0.8.0+build' 'v0.8.0' same
    Test-VersionOrder '0.8.0-rc.2' 'v0.8.0' newer
    Test-VersionOrder '0.99999999999999999999.0' 'v0.100000000000000000000.0' newer
    Test-VersionOrder '1.0.2147483649' 'v1.0.2147483648' older
    foreach ($tag in 'v0.08.0','v0.8','v0.8.0.0','v0.x.1','v0.9.0-preview','v0.9.0/extra') {
        Test-VersionOrder '0.8.0' $tag invalid
    }
    Write-Output 'OK numeric version order and invalid tags'
    $app = [Windows.Application]::new()
    $app.ShutdownMode = 'OnExplicitShutdown'
    $stableRelease = { param($handler) $handler.Reply(200, '{"tag_name":"v0.5.10","draft":false,"prerelease":false,"html_url":"https://example.invalid/"}') }
    Test-Startup 'newer stable release, German and Later' '0.5.9' 'de' $stableRelease '0.5.10'
    Test-Startup 'stable release after the running development build, English and Download' '0.5.10-dev' 'en' $stableRelease '0.5.10'
    Test-Startup 'same release' '0.5.10' 'de' $stableRelease
    Test-Startup 'verified asset' '0.5.9' 'en' {
        param($handler)
        $handler.Reply(200, '{"tag_name":"v0.5.10","draft":false,"prerelease":false,"assets":[{"name":"FX-Brush-Viewer.exe","digest":"sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef"}]}')
    } '0.5.10'
    Test-Startup 'older release' '0.5.11' 'en' $stableRelease
    Test-Startup 'offline' '0.5.9' 'de' { param($handler) $handler.GoOffline() }
    Test-Startup 'request timeout' '0.5.9' 'en' {}
    Test-Startup 'GitHub error' '0.5.9' 'en' { param($handler) $handler.Reply(503, '{"message":"Unavailable"}') }
    Test-Startup 'no published release' '0.5.9' 'de' { param($handler) $handler.Reply(404, '{}') }
    Test-Startup 'invalid response' '0.5.9' 'en' { param($handler) $handler.Reply(200, 'invalid') }
    Test-Startup 'draft' '0.5.9' 'de' { param($handler) $handler.Reply(200, '{"tag_name":"v0.5.10","draft":true,"prerelease":false}') }
    Test-Startup 'GitHub prerelease' '0.5.9' 'en' { param($handler) $handler.Reply(200, '{"tag_name":"v0.5.10","draft":false,"prerelease":true}') }
    Test-Startup 'prerelease tag' '0.5.9' 'en' { param($handler) $handler.Reply(200, '{"tag_name":"v0.5.10-rc.1","draft":false,"prerelease":false}') }
}
finally {
    if ($null -ne $app) { $app.Shutdown() }
    [Threading.SynchronizationContext]::SetSynchronizationContext($previous)
    $directory.Delete($true)
}
