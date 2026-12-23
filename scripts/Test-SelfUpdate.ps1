<#
Tests WinVora's own update from inside the app, end to end:
install an older version, click "update now", download, verify, install, restart.

Everything is isolated. The test edition has its own AppId, program folder and data
folder, installs without administrator rights and only accepts a feed on this PC.
An installed WinVora and its settings are never touched.

Not covered: the Windows administrator prompt and the download from GitHub itself.
#>
param(
    [string]$WorkDirectory = (Join-Path ([System.IO.Path]::GetTempPath()) 'WinVora-SelfUpdateTest'),
    [string]$OldVersion = '0.0.1',
    [string]$NewVersion = '0.0.2',
    [ValidateSet('Success', 'BadChecksum', 'InstallerFails', 'Pages')]
    [string[]]$Scenario = @('BadChecksum', 'InstallerFails', 'Success', 'Pages'),
    [switch]$SkipBuild,
    [string]$ScreenshotDirectory
)

$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'PowerShell 7 is required.' }
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type -Namespace WinVoraTest -Name Native -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool PrintWindow(System.IntPtr window, System.IntPtr target, uint flags);
'@

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$work = [System.IO.Path]::GetFullPath($WorkDirectory)
$installDirectory = Join-Path $work 'installed'
$dataDirectory = Join-Path $work 'data'
$installerDirectory = Join-Path $work 'installers'
$testExe = Join-Path $installDirectory 'WinVora.exe'
$testAppId = '7D0B6C52-51C5-4F0E-9C1B-5E1F7E57A001'
$uninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{$testAppId}_is1"

function Get-TestProcess {
    Get-Process -Name WinVora -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $testExe }
}

function Stop-TestProcess {
    Get-TestProcess | Stop-Process -Force -ErrorAction SilentlyContinue
    Wait-Until 'the test edition to stop' 15 { -not (Get-TestProcess) } | Out-Null
}

function Wait-Until([string]$What, [int]$Seconds, [scriptblock]$Condition) {
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    while ($watch.Elapsed.TotalSeconds -lt $Seconds) {
        $result = & $Condition
        if ($result) { Write-Verbose ("{0:HH:mm:ss.f} {1} after {2:N1} s" -f (Get-Date), $What, $watch.Elapsed.TotalSeconds); return $result }
        Start-Sleep -Milliseconds 250
    }
    throw "Timed out after $Seconds s waiting for $What."
}

function Assert-That([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw "FAILED: $Message" }
    Write-Host "  ok  $Message"
}

function Invoke-Parallel([object[]]$Commands) {
    $running = foreach ($command in $Commands) {
        $log = Join-Path $work "$($command.Name).log"
        $process = Start-Process -FilePath $command.File -ArgumentList $command.Arguments -PassThru -NoNewWindow `
            -RedirectStandardOutput $log -RedirectStandardError "$log.err"
        $null = $process.Handle
        [pscustomobject]@{ Name = $command.Name; Process = $process; Log = $log }
    }
    foreach ($item in $running) {
        $item.Process.WaitForExit()
        if ($item.Process.ExitCode -ne 0) {
            Get-Content -LiteralPath $item.Log -Tail 25 | Write-Host
            Get-Content -LiteralPath "$($item.Log).err" -Tail 25 | Write-Host
            throw "$($item.Name) failed with exit code $($item.Process.ExitCode)."
        }
    }
}

function New-TestInstallerScript([string]$Version, [string]$PublishDirectory) {
    # Uses the real installer script, so changes to it are tested as well.
    $text = Get-Content -LiteralPath (Join-Path $root 'Packaging\WinVoraSetup.iss') -Raw
    $replacements = [ordered]@{
        '#define MyAppName "WinVora"'                      = '#define MyAppName "WinVora Selbsttest"'
        '{{A6F1C2B4-9E3D-4F7A-8B21-3D4E5F6A7B8C}'          = "{{$testAppId}"
        '..\publish\'                                      = "$PublishDirectory\"
        '..\Assets\'                                       = "$root\Assets\"
        'OutputDir=..\installer_output'                    = "OutputDir=$installerDirectory`r`nPrivilegesRequired=lowest"
        'OutputBaseFilename=WinVora-Setup-{#MyAppVersion}' = "OutputBaseFilename=WinVora-Setup-$Version"
        'Compression=lzma2'                                = 'Compression=zip/1'
        'SolidCompression=yes'                             = 'SolidCompression=no'
    }
    foreach ($entry in $replacements.GetEnumerator()) {
        if (-not $text.Contains($entry.Key)) { throw "Installer script no longer contains '$($entry.Key)'." }
        $text = $text.Replace($entry.Key, $entry.Value)
    }
    $path = Join-Path $work "setup-$Version.iss"
    Set-Content -LiteralPath $path -Value $text -Encoding utf8BOM
    $path
}

# Start-Process -Wait would also wait for the WinVora that the installer starts.
function Invoke-Setup([string]$Path, [string]$ExtraArgument) {
    $arguments = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', $ExtraArgument) | Where-Object { $_ }
    $process = Start-Process -FilePath $Path -ArgumentList $arguments -PassThru
    $null = $process.Handle
    if (-not $process.WaitForExit(120000)) { throw "$Path did not finish." }
    if ($process.ExitCode -ne 0) { throw "$Path failed with exit code $($process.ExitCode)." }
}

function Find-InnoCompiler {
    $found = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    ) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $found) { throw 'Inno Setup 6 was not found.' }
    $found
}

function Start-Feed([string]$InstallerPath, [string]$Digest) {
    $listener = [System.Net.HttpListener]::new()
    $port = Get-Random -Minimum 20000 -Maximum 60000
    $base = "http://localhost:$port/"
    $listener.Prefixes.Add($base)
    $listener.Start()
    $job = Start-ThreadJob -ArgumentList $listener, $base, $InstallerPath, $Digest, $NewVersion -ScriptBlock {
        param($listener, $base, $installer, $digest, $version)
        $release = @{
            tag_name = "v$version"; draft = $false; prerelease = $false; body = 'Self-update test'
            assets = @(@{
                name = "WinVora-Setup-$version.exe"
                browser_download_url = "${base}WinVora-Setup-$version.exe"
                digest = "sha256:$digest"
            })
        }
        while ($listener.IsListening) {
            try { $context = $listener.GetContext() } catch { break }
            try {
                if ($context.Request.Url.AbsolutePath -like '*.exe') {
                    $file = [System.IO.File]::OpenRead($installer)
                    try {
                        $context.Response.ContentLength64 = $file.Length
                        $file.CopyTo($context.Response.OutputStream)
                    }
                    finally { $file.Dispose() }
                }
                else {
                    $body = if ($context.Request.Url.AbsolutePath -eq '/releases') { ConvertTo-Json @($release) -Depth 5 -AsArray }
                        else { ConvertTo-Json $release -Depth 5 }
                    $bytes = [System.Text.Encoding]::UTF8.GetBytes($body)
                    $context.Response.ContentLength64 = $bytes.Length
                    $context.Response.OutputStream.Write($bytes)
                }
            }
            catch { }
            finally { try { $context.Response.Close() } catch { } }
        }
    }
    [pscustomobject]@{ Listener = $listener; Job = $job; Url = $base }
}

function Stop-Feed($Feed) {
    if (-not $Feed) { return }
    $Feed.Listener.Close()
    $Feed.Job | Remove-Job -Force
}

# ---- UI Automation: presses the real buttons without mouse or keyboard ----
function Find-Element([int]$ProcessId, [string]$Property, [string]$Value) {
    $automation = [System.Windows.Automation.AutomationElement]
    $byProcess = [System.Windows.Automation.PropertyCondition]::new($automation::ProcessIdProperty, $ProcessId)
    $byValue = [System.Windows.Automation.PropertyCondition]::new($automation::"${Property}Property", $Value)
    foreach ($window in $automation::RootElement.FindAll('Children', $byProcess)) {
        $match = $window.FindFirst('Descendants', $byValue)
        if ($match) { return $match }
    }
}

function Find-TextLike([int]$ProcessId, [string]$Pattern) {
    $automation = [System.Windows.Automation.AutomationElement]
    $byProcess = [System.Windows.Automation.PropertyCondition]::new($automation::ProcessIdProperty, $ProcessId)
    $texts = [System.Windows.Automation.PropertyCondition]::new(
        $automation::ControlTypeProperty, [System.Windows.Automation.ControlType]::Text)
    foreach ($window in $automation::RootElement.FindAll('Children', $byProcess)) {
        foreach ($text in $window.FindAll('Descendants', $texts)) {
            if ($text.Current.Name -like $Pattern) { return $text.Current.Name }
        }
    }
}

function Invoke-Element($Element) {
    $Element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Save-Screenshot([string]$Name) {
    if (-not $ScreenshotDirectory) { return }
    $process = Get-TestProcess | Select-Object -First 1
    if (-not $process) { return }
    $automation = [System.Windows.Automation.AutomationElement]
    $byProcess = [System.Windows.Automation.PropertyCondition]::new($automation::ProcessIdProperty, $process.Id)
    New-Item -ItemType Directory -Force $ScreenshotDirectory | Out-Null
    $index = 0
    $windowClass = [System.Windows.Automation.PropertyCondition]::new($automation::ClassNameProperty, 'WinUIDesktopWin32WindowClass')
    $windows = foreach ($main in $automation::RootElement.FindAll('Children', $byProcess)) { $main; $main.FindAll('Children', $windowClass) }
    foreach ($window in $windows) {
        $area = $window.Current.BoundingRectangle
        if ($area.IsEmpty -or $area.Width -lt 200) { continue }
        $bitmap = [System.Drawing.Bitmap]::new([int]$area.Width, [int]$area.Height)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        try {
            # Draws only WinVora itself, never whatever else is on the screen.
            $target = $graphics.GetHdc()
            try { [void][WinVoraTest.Native]::PrintWindow([IntPtr]$window.Current.NativeWindowHandle, $target, 2) }
            finally { $graphics.ReleaseHdc($target) }
            $bitmap.Save((Join-Path $ScreenshotDirectory "$Name-$index.png"))
        }
        finally { $graphics.Dispose(); $bitmap.Dispose() }
        $index++
    }
}

function Start-TestEdition {
    $process = Start-Process -FilePath $testExe -WorkingDirectory $installDirectory -PassThru
    Wait-Until 'the main window' 60 { Find-Element $process.Id AutomationId NavSettingsButton } | Out-Null
    $process
}

function Install-OldVersion {
    Stop-TestProcess
    if (Test-Path -LiteralPath $dataDirectory) { Remove-Item -LiteralPath $dataDirectory -Recurse -Force }
    New-Item -ItemType Directory $dataDirectory | Out-Null
    # The first-run dialogs are not part of this test, the cleanup marker keeps scheduled tasks alone.
    '{ "HasChosenLanguage": true, "IntroductionDone": true, "ShowSensorHint": false }' |
        Set-Content -LiteralPath (Join-Path $dataDirectory 'settings.json')
    '' | Set-Content -LiteralPath (Join-Path $dataDirectory '.legacy-maintenance-task-cleaned-v1')
    # Sample data for the Undo page and the weekly report. The startup entry is only shown, never restored.
    $earlier = [DateTime]::UtcNow.AddDays(-3).ToString('o')
    ConvertTo-Json @(
        @{ TimestampUtc = $earlier; Kind = 0; Target = 'NotifyRestartRequired'; Name = 'NotifyRestartRequired'; OldValue = 'false'; NewValue = 'true' }
        @{ TimestampUtc = $earlier; Kind = 2; Target = 'WinVora Selbsttest Beispiel'; Name = 'WinVora Selbsttest Beispiel'; OldValue = 'C:\gibt-es-nicht.exe' }
    ) | Set-Content -LiteralPath (Join-Path $dataDirectory 'changes.json')
    ConvertTo-Json @(@{
        CapturedUtc = $earlier; Programs = @{ 'Altes Beispielprogramm|WinVora' = '1.0' }
        StartupEntries = @('Alter Beispieleintrag|C:\gibt-es-nicht.exe'); DriveFreeBytes = @{ 'C:\' = 1GB }; WatchedFolderBytes = @{}
    }) -Depth 4 | Set-Content -LiteralPath (Join-Path $dataDirectory 'pc-history.json')
    Invoke-Setup (Join-Path $installerDirectory "WinVora-Setup-$OldVersion.exe") "/DIR=`"$installDirectory`""
    # The installer starts WinVora when it finishes.
    Wait-Until 'the installer to start WinVora' 30 { Get-TestProcess } | Out-Null
    $process = Get-TestProcess | Select-Object -First 1
    Wait-Until 'the main window' 60 { Find-Element $process.Id AutomationId NavSettingsButton } | Out-Null
    $process
}

function Request-Update([System.Diagnostics.Process]$Process) {
    # Wait for the silent background check, as a user would see it.
    Wait-Until 'the update badge' 60 {
        (Get-Content -LiteralPath (Join-Path $dataDirectory 'log.txt') -Raw) -match "Version $([regex]::Escape($NewVersion)) verf"
    } | Out-Null
    Invoke-Element (Find-Element $Process.Id AutomationId NavSettingsButton)
    $button = Wait-Until 'the update button' 30 { Find-Element $Process.Id Name 'Jetzt aktualisieren' }
    Invoke-Element $button
    $confirm = Wait-Until 'the confirmation' 30 { Find-Element $Process.Id AutomationId PrimaryButton }
    Save-Screenshot "confirm-$($script:currentScenario)"
    Invoke-Element $confirm
}

function Assert-NoCrash {
    $log = Get-Content -LiteralPath (Join-Path $dataDirectory 'log.txt') -Raw
    Assert-That ($log -notmatch 'UnhandledException') 'WinVora closed without a crash'
}

function Get-InstalledVersion { (Get-Item -LiteralPath $testExe).VersionInfo.ProductVersion }

function Test-Success {
    $feed = Start-Feed $newInstaller (Get-FileHash -LiteralPath $newInstaller).Hash
    $env:WINVORA_UPDATE_TEST_FEED = $feed.Url
    try {
        $old = Install-OldVersion
        Assert-That ((Get-InstalledVersion) -eq $OldVersion) "old version $OldVersion is installed"
        Request-Update $old
        Assert-That ($old.WaitForExit(60000)) 'WinVora closes for the installer'
        Assert-NoCrash
        $new = Wait-Until 'WinVora to come back' 120 {
            Get-TestProcess | Where-Object { $_.Id -ne $old.Id } | Select-Object -First 1
        }
        Assert-That ((Get-InstalledVersion) -eq $NewVersion) "new version $NewVersion is installed and restarted by itself"
        $message = Wait-Until 'the success message' 60 { Find-TextLike $new.Id "*auf Version $NewVersion aktualisiert*" }
        Assert-That ([bool]$message) "WinVora reports: $message"
        Save-Screenshot 'success'
        Wait-Until 'the installer to finish' 60 { -not (Get-Process -Name "WinVora-Setup-$NewVersion*" -ErrorAction SilentlyContinue) } | Out-Null
        Assert-That (@(Get-TestProcess).Count -eq 1) 'exactly one WinVora is running'
        Assert-That ((Get-ItemProperty $uninstallKey).DisplayVersion -eq $NewVersion) 'Windows lists the new version'
        Assert-That (-not (Test-Path (Join-Path $dataDirectory 'pending-update.json'))) 'no unfinished attempt is left behind'
        Assert-That ((Get-Content (Join-Path $dataDirectory 'settings.json') -Raw) -match 'HasChosenLanguage') 'settings survive the update'
        $published = Join-Path $work 'publish-new'
        $different = Get-ChildItem -LiteralPath $published -Recurse -File | Where-Object {
            $target = Join-Path $installDirectory ([System.IO.Path]::GetRelativePath($published, $_.FullName))
            -not (Test-Path -LiteralPath $target) -or
                (Get-FileHash -LiteralPath $target).Hash -ne (Get-FileHash -LiteralPath $_.FullName).Hash
        }
        Assert-That (-not $different) 'every installed file matches the new version'
    }
    finally { Stop-TestProcess; Stop-Feed $feed }
}

function Test-BadChecksum {
    $feed = Start-Feed $newInstaller ('0' * 64)
    $env:WINVORA_UPDATE_TEST_FEED = $feed.Url
    try {
        $old = Install-OldVersion
        Request-Update $old
        $message = Wait-Until 'the error message' 60 { Find-TextLike $old.Id '*besch*digt oder unvollst*' }
        Assert-That ([bool]$message) "a damaged download is refused: $message"
        Assert-That (-not $old.HasExited) 'WinVora stays open'
        Assert-That ((Get-InstalledVersion) -eq $OldVersion) 'the old version is unchanged'
        Save-Screenshot 'bad-checksum'
    }
    finally { Stop-TestProcess; Stop-Feed $feed }
}

function Test-InstallerFails {
    $feed = Start-Feed $failingInstaller (Get-FileHash -LiteralPath $failingInstaller).Hash
    $env:WINVORA_UPDATE_TEST_FEED = $feed.Url
    try {
        $old = Install-OldVersion
        Request-Update $old
        Assert-That ($old.WaitForExit(60000)) 'WinVora closes for the installer'
        Assert-NoCrash
        Wait-Until 'the failing installer to finish' 60 { -not (Get-Process -Name "WinVora-Setup-$NewVersion*" -ErrorAction SilentlyContinue) } | Out-Null
        $again = Start-TestEdition
        $message = Wait-Until 'the failure message' 60 { Find-TextLike $again.Id "*$NewVersion wurde nicht abgeschlossen*" }
        Assert-That ([bool]$message) "the next start explains the failed update: $message"
        Assert-That ((Get-InstalledVersion) -eq $OldVersion) 'the old version still works'
        Save-Screenshot 'installer-fails'
    }
    finally { Stop-TestProcess; Stop-Feed $feed }
}

# Opens every page and window once. The only thing pressed on them is one undo button.
function Test-Pages {
    $feed = Start-Feed $newInstaller (Get-FileHash -LiteralPath $newInstaller).Hash
    $env:WINVORA_UPDATE_TEST_FEED = $feed.Url
    try {
        $process = Install-OldVersion
        foreach ($page in 'Updates', 'Uninstall', 'Autostart', 'System', 'Performance', 'Processes', 'Cleaner',
            'Changes', 'History', 'Undo', 'Overview', 'Settings', 'Changelog') {
            $button = Find-Element $process.Id AutomationId "Nav${page}Button"
            if (-not $button) { throw "FAILED: the sidebar entry for $page is missing" }
            Invoke-Element $button
            Start-Sleep -Milliseconds 1200
            if ($process.HasExited) { throw "FAILED: WinVora closed on page $page" }
            Save-Screenshot "page-$page"
            if ($page -eq 'Changes') {
                Wait-Until 'the weekly report to compare with an earlier day' 60 { Find-TextLike $process.Id '*neu · 1 entfernt · *' } | Out-Null
                Save-Screenshot 'weekly-report'
            }
            if ($page -eq 'Undo') {
                Invoke-Element (Wait-Until 'the undo button' 20 { Find-Element $process.Id Name 'Neustart-Benachrichtigungen zurücknehmen' })
                Wait-Until 'the setting to be restored' 20 {
                    (Get-Content -LiteralPath (Join-Path $dataDirectory 'settings.json') -Raw | ConvertFrom-Json).NotifyRestartRequired -eq $false
                } | Out-Null
                Wait-Until 'the page to show it' 20 { Find-TextLike $process.Id 'Zurückgenommen' } | Out-Null
                Assert-That (@(Get-Content -LiteralPath (Join-Path $dataDirectory 'changes.json') -Raw | ConvertFrom-Json).Count -eq 2) 'undoing is not recorded as a new change'
                Save-Screenshot 'undo-done'
            }
        }
        Assert-That ([bool](Find-TextLike $process.Id '*Wartung*')) 'the settings window is complete'
        Assert-That ([bool](Find-TextLike $process.Id 'Version 0.8.6')) 'the changelog lists earlier versions'
        $log = Get-Content -LiteralPath (Join-Path $dataDirectory 'log.txt') -Raw
        $errors = [regex]::Matches($log, 'FEHLER in (.+)') | ForEach-Object { $_.Groups[1].Value.Trim() } | Sort-Object -Unique
        if ($errors) { Write-Host "  logged: $($errors -join ' | ')" }
        Assert-That (-not ($errors -match 'UnhandledException|Logiktests')) 'all pages open without a crash'
    }
    finally { Stop-TestProcess; Stop-Feed $feed }
}

# ---- Preparation ----
New-Item -ItemType Directory -Force $work, $installerDirectory | Out-Null
$newInstaller = Join-Path $installerDirectory "WinVora-Setup-$NewVersion.exe"
$failingInstaller = Join-Path $installerDirectory 'WinVora-Setup-failing.exe'
$total = [System.Diagnostics.Stopwatch]::StartNew()
if (-not $SkipBuild) {
    Write-Host 'Building both test versions...'
    Invoke-Parallel @(foreach ($item in @(@('old', $OldVersion), @('new', $NewVersion))) {
        @{ Name = "publish-$($item[0])"; File = 'dotnet'; Arguments = @(
            'publish', "`"$root\WinVora.csproj`"", '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true',
            '-p:WindowsAppSDKSelfContained=true', '-p:WinVoraUpdateTest=true', "-p:Version=$($item[1])",
            '--artifacts-path', "`"$work\build-$($item[0])`"", '-o', "`"$work\publish-$($item[0])`"", '-nodeReuse:false') }
    })

    Write-Host 'Building the test installers...'
    $failingScript = Join-Path $work 'setup-failing.iss'
    @"
[Setup]
AppId={{$testAppId-failing}
AppName=WinVora Selbsttest
AppVersion=$NewVersion
DefaultDirName={autopf}\WinVora Selbsttest
PrivilegesRequired=lowest
OutputDir=$installerDirectory
OutputBaseFilename=WinVora-Setup-failing
[Code]
function InitializeSetup: Boolean;
begin
  Result := False;
end;
"@ | Set-Content -LiteralPath $failingScript -Encoding utf8BOM
    $compiler = Find-InnoCompiler
    Invoke-Parallel @(
        @{ Name = 'setup-old'; File = $compiler; Arguments = "`"$(New-TestInstallerScript $OldVersion "$work\publish-old")`"" }
        @{ Name = 'setup-new'; File = $compiler; Arguments = "`"$(New-TestInstallerScript $NewVersion "$work\publish-new")`"" }
        @{ Name = 'setup-failing'; File = $compiler; Arguments = "`"$failingScript`"" }
    )
    Write-Host ("Prepared after {0:N0} s." -f $total.Elapsed.TotalSeconds)
}

$env:WINVORA_UPDATE_TEST_DATA = $dataDirectory
try {
    foreach ($name in $Scenario) {
        Write-Host "Scenario: $name"
        $script:currentScenario = $name
        try { & "Test-$name" }
        catch {
            foreach ($file in 'log.txt', 'update-install.log') {
                $log = Join-Path $dataDirectory $file
                if (Test-Path -LiteralPath $log) { Write-Host "--- $file ---"; Get-Content -LiteralPath $log -Tail 40 | Write-Host }
            }
            throw
        }
    }
}
finally {
    Stop-TestProcess
    $uninstaller = Join-Path $installDirectory 'unins000.exe'
    if (Test-Path -LiteralPath $uninstaller) {
        Invoke-Setup $uninstaller
        # The uninstaller continues from a copy of itself.
        Wait-Until 'the uninstaller' 30 { -not (Test-Path -LiteralPath $uninstallKey) -and -not (Test-Path -LiteralPath $uninstaller) } | Out-Null
    }
    Get-ChildItem -LiteralPath ([System.IO.Path]::GetTempPath()) -File -Filter "WinVora-Setup-${NewVersion}_*.exe" |
        Remove-Item -Force -ErrorAction SilentlyContinue
    Remove-Item Env:WINVORA_UPDATE_TEST_DATA, Env:WINVORA_UPDATE_TEST_FEED -ErrorAction SilentlyContinue
}
Assert-That (-not (Test-Path $uninstallKey)) 'the test edition is uninstalled again'
Write-Host ("Self-update test passed ({0:N0} s)." -f $total.Elapsed.TotalSeconds)
