<#
Opens every page at several display scales and text sizes, clicks the sidebar with a real
mouse and walks through each page with the Tab key.

It changes the display scale and the Windows text size and uses mouse and keyboard.
Meant for a build machine; use -AllowOnThisPc to run it elsewhere.
#>
param(
    [string]$WorkDirectory = (Join-Path ([System.IO.Path]::GetTempPath()) 'WinVora-LayoutTest'),
    # Display scale / text size / window size in pixels
    [string[]]$Layout = @('100/100/1920x1032', '125/100/1920x1032', '150/100/1920x1032', '100/150/1920x1032', '150/150/1920x1032', '125/200/1920x1032', '150/100/1280x900'),
    [string[]]$Page = @('Updates', 'Uninstall', 'Autostart', 'System', 'Tab:Internet', 'Tab:Privacy', 'Performance', 'Processes', 'Tab:Usage', 'Tab:Day', 'Cleaner', 'Tab:DiskUsage', 'Tab:Duplicates', 'History', 'Tab:Undo', 'Tab:Changes', 'Overview'),
    [int]$TabLimit = 70,
    [switch]$SkipBuild,
    [switch]$SkipKeyboard,
    [switch]$TimeUninstall,
    [switch]$SkipPages,
    # Settings, changelog and dialogs with the keyboard
    [switch]$Dialogs,
    [ValidateSet('de', 'en')][string]$Language = 'de',
    [switch]$AllowOnThisPc,
    [switch]$ReportOnly,
    [string]$ScreenshotDirectory
)

$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'PowerShell 7 is required.' }
if ($env:GITHUB_ACTIONS -ne 'true' -and -not $AllowOnThisPc) { throw 'This test takes over mouse, keyboard and display scale. Use -AllowOnThisPc to run it here.' }
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$work = [System.IO.Path]::GetFullPath($WorkDirectory)
$dataDirectory = Join-Path $work 'data'
$testExe = Join-Path $work 'publish\WinVora.exe'
. (Join-Path $PSScriptRoot 'TestEdition.ps1')

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
namespace WinVoraTest {
public static class Desk {
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, uint x, uint y, uint data, UIntPtr extra);
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint paths, byte[] path, ref uint modes, byte[] mode, IntPtr topology);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(byte[] packet);
    [DllImport("user32.dll")] static extern int DisplayConfigSetDeviceInfo(byte[] packet);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string device, int mode, byte[] data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsW(byte[] data, uint flags);
    static readonly int[] Scales = { 100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500 };
    public static void Aware() { SetProcessDpiAwarenessContext(new IntPtr(-4)); SetThreadDpiAwarenessContext(new IntPtr(-4)); }
    public static void Click(int x, int y) { SetCursorPos(x, y); System.Threading.Thread.Sleep(60); mouse_event(2, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(30); mouse_event(4, 0, 0, 0, UIntPtr.Zero); }
    public static void Move(int x, int y) { SetCursorPos(x, y); }
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] public static extern bool IsHungAppWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    public static void Chord(byte modifier, byte key) { keybd_event(modifier, 0, 0, UIntPtr.Zero); Key(key); keybd_event(modifier, 0, 2, UIntPtr.Zero); }
    public static void Key(byte key) { keybd_event(key, 0, 0, UIntPtr.Zero); keybd_event(key, 0, 2, UIntPtr.Zero); }
    // DEVMODEW is 220 bytes: dmSize at 68, dmFields at 72, width at 172, height at 176.
    public static int Resolution(int width, int height) {
        var mode = new byte[220];
        BitConverter.GetBytes((short)220).CopyTo(mode, 68);
        if (!EnumDisplaySettingsW(null, -1, mode)) return -100;
        BitConverter.GetBytes(0x180000).CopyTo(mode, 72);
        BitConverter.GetBytes(width).CopyTo(mode, 172);
        BitConverter.GetBytes(height).CopyTo(mode, 176);
        return ChangeDisplaySettingsW(mode, 0);
    }
    static byte[] Packet(int type, int size, byte[] path) {
        var packet = new byte[size];
        BitConverter.GetBytes(type).CopyTo(packet, 0);
        BitConverter.GetBytes(size).CopyTo(packet, 4);
        Array.Copy(path, 0, packet, 8, 12);
        return packet;
    }
    public static string Scale(int percent) {
        uint paths, modes;
        GetDisplayConfigBufferSizes(2, out paths, out modes);
        var path = new byte[paths * 72]; var mode = new byte[modes * 64];
        int result = QueryDisplayConfig(2, ref paths, path, ref modes, mode, IntPtr.Zero);
        if (result != 0) return "query failed: " + result;
        var get = Packet(-3, 32, path);
        result = DisplayConfigGetDeviceInfo(get);
        if (result != 0) return "read failed: " + result;
        int minimum = BitConverter.ToInt32(get, 20), maximum = BitConverter.ToInt32(get, 28);
        int wanted = Array.IndexOf(Scales, percent) + minimum;
        if (wanted > maximum) return "not offered, maximum is " + Scales[maximum - minimum];
        var set = Packet(-4, 24, path);
        BitConverter.GetBytes(wanted).CopyTo(set, 20);
        result = DisplayConfigSetDeviceInfo(set);
        return result == 0 ? "ok" : "write failed: " + result;
    }
}}
'@
[WinVoraTest.Desk]::Aware()

$problems = [System.Collections.Generic.List[string]]::new()
function Add-Problem([string]$Text) { if (-not $problems.Contains($Text)) { $problems.Add($Text); Write-Host "  !!  $Text" } }

$automation = [System.Windows.Automation.AutomationElement]
$interactive = [System.Windows.Automation.OrCondition]::new([System.Windows.Automation.Condition[]]@(
    foreach ($type in 'Button', 'Edit', 'CheckBox', 'ComboBox', 'Hyperlink') {
        [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, [System.Windows.Automation.ControlType]::$type)
    }))
$cache = [System.Windows.Automation.CacheRequest]::new()
foreach ($property in 'NameProperty', 'AutomationIdProperty', 'BoundingRectangleProperty', 'IsOffscreenProperty', 'ControlTypeProperty') { $cache.Add($automation::$property) }

function Get-Describe($Info) { "$($Info.ControlType.ProgrammaticName -replace '^ControlType\.') '$($Info.Name)' [$($Info.AutomationId)]" }

function Start-Edition([int]$Width, [int]$Height) {
    if (Test-Path -LiteralPath $dataDirectory) { Remove-Item -LiteralPath $dataDirectory -Recurse -Force }
    New-Item -ItemType Directory $dataDirectory | Out-Null
    @{ HasChosenLanguage = $true; Language = $Language; IntroductionDone = $true; ShowSensorHint = $false; WindowX = 0; WindowY = 0; WindowWidth = $Width; WindowHeight = $Height } |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $dataDirectory 'settings.json')
    '' | Set-Content -LiteralPath (Join-Path $dataDirectory '.legacy-maintenance-task-cleaned-v1')
    $process = Start-Process -FilePath $testExe -WorkingDirectory (Split-Path $testExe) -PassThru
    Wait-Until 'the main window' 60 { Find-Element $process.Id AutomationId NavSettingsButton } | Out-Null
    # The splash screen covers the window for about a second and the window grows afterwards.
    Wait-Until 'the final window size' 30 {
        $process.Refresh()
        $process.MainWindowHandle -ne 0 -and $automation::FromHandle($process.MainWindowHandle).Current.BoundingRectangle.Width -ge ($Width - 40)
    } | Out-Null
    Start-Sleep -Milliseconds 800
    $process
}

# German text while English is selected. Program names on the build machine are English.
$germanText = '[äöüÄÖÜß]|\b(und|oder|nicht|wird|werden|wurde|keine?|kein|noch|für|ist|sind|auf|vom|bis|aktiv|Dateien|Einstellungen|Programme|Speicher|Verlauf|Suchen|Fehler|Zuletzt|Heute|Sicherheit|Abbrechen|Laufwerk|Neustart)\b'
function Test-English([System.Windows.Automation.AutomationElement]$Window, [string]$Where) {
    if ($Language -ne 'en') { return }
    $scope = $cache.Activate()
    try { $elements = @($Window.FindAll('Descendants', [System.Windows.Automation.Condition]::TrueCondition)) } finally { $scope.Dispose() }
    foreach ($text in $elements.Cached.Name | Where-Object { $_ -cmatch $germanText } | Select-Object -Unique) { Add-Problem "$Where`: German text: $text" }
}

function Test-Window([System.Diagnostics.Process]$Process, [string]$Where, [IntPtr]$Handle = $Process.MainWindowHandle) {
    $window = $automation::FromHandle($Handle)
    Test-English $window $Where
    $area = $window.Current.BoundingRectangle
    $scope = $cache.Activate()
    try { $elements = @($window.FindAll('Descendants', $interactive)) } finally { $scope.Dispose() }
    $visible = foreach ($element in $elements) {
        $info = $element.Cached
        $box = $info.BoundingRectangle
        if ($info.IsOffscreen -or $box.IsEmpty -or $box.Width -lt 2) { continue }
        if ($box.Right -gt $area.Right + 1 -or $box.Left -lt $area.Left - 1) { Add-Problem "$Where`: cut off at the window edge: $(Get-Describe $info)" }
        if (-not $info.Name) { Add-Problem "$Where`: no name for screen readers: $(Get-Describe $info)" }
        $info
    }
    # The toolbar is a single row, nothing may lie on top of something else there.
    $bar = @($visible | Where-Object { $_.AutomationId -match '^(Winget|Uninstall|Storage|Refresh|StartUpdate|UpdateChannel|ExpandAll|CollapseAll|PcReport|DashboardCustomize)' })
    for ($i = 0; $i -lt $bar.Count; $i++) {
        for ($j = $i + 1; $j -lt $bar.Count; $j++) {
            $overlap = [System.Windows.Rect]::Intersect($bar[$i].BoundingRectangle, $bar[$j].BoundingRectangle)
            if (-not $overlap.IsEmpty -and $overlap.Width -gt 2 -and $overlap.Height -gt 2) { Add-Problem "$Where`: overlapping: $(Get-Describe $bar[$i]) and $(Get-Describe $bar[$j])" }
        }
    }
}

# A tab belongs to the page opened before it.
function Test-Tab([System.Diagnostics.Process]$Process, [string]$Name, [string]$Where) {
    $tab = Find-Element $Process.Id AutomationId "PageTab$Name"
    if (-not $tab -or $tab.Current.IsOffscreen) { Add-Problem "$Where`: tab $Name is missing or not visible"; return }
    $box = $tab.Current.BoundingRectangle
    [WinVoraTest.Desk]::Click([int]($box.Left + $box.Width / 2), [int]($box.Top + $box.Height / 2))
    Start-Sleep -Milliseconds 900
    $tab = Find-Element $Process.Id AutomationId "PageTab$Name"
    if (-not $tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected) { Add-Problem "$Where`: a click on tab $Name does not open it" }
}

function Test-Mouse([System.Diagnostics.Process]$Process, [string]$Name, [string]$Where) {
    if ($Name -like 'Tab:*') { Test-Tab $Process $Name.Substring(4) $Where; return }
    $button = Find-Element $Process.Id AutomationId "Nav${Name}Button"
    if (-not $button) { Add-Problem "$Where`: sidebar entry $Name is missing"; return }
    if ($button.Current.IsOffscreen) { $button.SetFocus(); Start-Sleep -Milliseconds 300 }
    $box = $button.Current.BoundingRectangle
    if ($box.IsEmpty -or $button.Current.IsOffscreen) { Add-Problem "$Where`: sidebar entry $Name cannot be scrolled into view"; Invoke-Element $button; Start-Sleep -Milliseconds 700; return }
    # Close to the edges a shifted hit test shows first.
    [WinVoraTest.Desk]::Click([int]($box.Left + $box.Width / 2), [int]($box.Top + $box.Height * 0.15))
    $selected = $false
    for ($try = 0; $try -lt 12 -and -not $selected; $try++) { Start-Sleep -Milliseconds 100; $selected = [bool]$button.Current.ItemStatus }
    if ($selected -and $button.Current.IsOffscreen) { Add-Problem "$Where`: the opened entry $Name is not visible in the sidebar" }
    if (-not $selected) { Add-Problem "$Where`: a click near the top of $Name does not open it"; Invoke-Element $button }
    Start-Sleep -Milliseconds 700
}

function Test-Keyboard([System.Diagnostics.Process]$Process, [string]$Name, [IntPtr]$Handle = $Process.MainWindowHandle, [int]$Limit = $TabLimit) {
    [void][WinVoraTest.Desk]::SetForegroundWindow($Handle)
    $area = $automation::FromHandle($Handle).Current.BoundingRectangle
    $order = [System.Collections.Generic.List[string]]::new()
    $first = $null
    $same = 0
    $last = $null
    for ($step = 0; $step -lt $Limit; $step++) {
        [WinVoraTest.Desk]::Key(9)
        Start-Sleep -Milliseconds 45
        try { $element = $automation::FocusedElement; $info = $element.Current; $id = $element.GetRuntimeId() -join '.' } catch { continue }
        if ($info.ProcessId -ne $Process.Id) { Add-Problem "Tab on $Name`: the focus leaves WinVora after $step steps"; break }
        if ($id -eq $last) { if (++$same -ge 3) { Add-Problem "Tab on $Name`: stuck at $(Get-Describe $info)"; break } } else { $same = 0 }
        $last = $id
        if ($step -gt 0 -and $id -eq $first) { break }
        if (-not $first) { $first = $id }
        $order.Add((Get-Describe $info))
        if (-not $info.Name) { Add-Problem "Tab on $Name`: focused element without a name: $(Get-Describe $info), class $($info.ClassName)" }
        # Scrolling to the focused element may still be running.
        if ($info.IsOffscreen -or $info.BoundingRectangle.IsEmpty) { Start-Sleep -Milliseconds 400; $info = $element.Current }
        $box = $info.BoundingRectangle
        if ($box.IsEmpty -or $box.Bottom -le $area.Top -or $box.Top -ge $area.Bottom -or $box.Right -gt $area.Right + 1) { Add-Problem "Tab on $Name`: focus is outside the window: $(Get-Describe $info) $box" }
    }
    # The list measures again every two seconds, which must not throw the focus out of it.
    if ($Name -eq 'Processes' -and @($order | Where-Object { $_ -match "^Button '(Details: |\d+ Prozesse zeigen)" }).Count -lt 25) { Add-Problem 'Tab on Processes: the focus does not get through the live list' }
    Write-Host "  Tab order on $Name ($($order.Count) stops): $(($order | Select-Object -First 45) -join ' > ')"
}

function Get-FocusId { try { $automation::FocusedElement.GetRuntimeId() -join '.' } catch { '' } }
function Get-FocusText { try { Get-Describe $automation::FocusedElement.Current } catch { 'nothing' } }

function Assert-Alive([System.Diagnostics.Process]$Process, [string]$After) {
    if (-not $Process.HasExited) { return }
    Get-Content (Join-Path $dataDirectory 'log.txt') -Tail 15 -ErrorAction SilentlyContinue | Write-Host
    Get-WinEvent -FilterHashtable @{ LogName = 'Application'; StartTime = (Get-Date).AddMinutes(-2) } -ErrorAction SilentlyContinue |
        Where-Object { $_.Message -match 'WinVora' } | Select-Object -First 4 | ForEach-Object { Write-Host $_.Message }
    throw "WinVora ended after $After, exit code $($Process.ExitCode)."
}

# After a side window closes, the main window has to be usable again.
function Wait-MainWindow([System.Diagnostics.Process]$Process, [string]$After) {
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    while ($clock.Elapsed.TotalSeconds -lt 20) {
        if (Find-Element $Process.Id AutomationId NavSettingsButton) { break }
        Assert-Alive $Process $After
        Start-Sleep -Milliseconds 100
    }
    $main = $Process.MainWindowHandle
    Write-Host ("  {0}: main window usable after {1} ms, visible {2}, minimized {3}, hung {4}, in front {5}" -f $After, $clock.ElapsedMilliseconds,
        [WinVoraTest.Desk]::IsWindowVisible($main), [WinVoraTest.Desk]::IsIconic($main), [WinVoraTest.Desk]::IsHungAppWindow($main), ([WinVoraTest.Desk]::GetForegroundWindow() -eq $main))
    if ($clock.Elapsed.TotalSeconds -lt 20) { return }
    Get-Content (Join-Path $dataDirectory 'log.txt') -Tail 15 -ErrorAction SilentlyContinue | Write-Host
    foreach ($child in $automation::RootElement.FindAll('Children', [System.Windows.Automation.Condition]::TrueCondition)) { Write-Host "    window $($child.Current.ProcessId) $($child.Current.ClassName) '$($child.Current.Name)'" }
    if ($env:GITHUB_ACTIONS -eq 'true') {
        dotnet tool install --global dotnet-stack | Out-Null
        & "$env:USERPROFILE\.dotnet\tools\dotnet-stack.exe" report -p $Process.Id | Select-Object -First 90 | Write-Host
    }
    throw "The main window is not usable after $After."
}

function Get-SideWindow([System.Diagnostics.Process]$Process) {
    $windowClass = [System.Windows.Automation.PropertyCondition]::new($automation::ClassNameProperty, 'WinUIDesktopWin32WindowClass')
    $byProcess = [System.Windows.Automation.PropertyCondition]::new($automation::ProcessIdProperty, $Process.Id)
    foreach ($main in $automation::RootElement.FindAll('Children', $byProcess)) {
        foreach ($window in @($main) + @($main.FindAll('Children', $windowClass))) {
            if ($window.Current.ClassName -eq 'WinUIDesktopWin32WindowClass' -and $window.Current.NativeWindowHandle -ne [int]$Process.MainWindowHandle) { return $window }
        }
    }
}

# Opens a dialog with the keyboard, walks through it with Tab and closes it with Escape.
function Test-Dialog([System.Diagnostics.Process]$Process, [string]$Name, $Opener, [scriptblock]$Open, [IntPtr]$Handle = $Process.MainWindowHandle) {
    if (-not $Opener) { Add-Problem "$Name`: the control that opens it is missing"; return }
    [void][WinVoraTest.Desk]::SetForegroundWindow($Handle)
    $Opener.SetFocus()
    Start-Sleep -Milliseconds 300
    $before = $Opener.GetRuntimeId() -join '.'
    $describe = Get-Describe $Opener.Current
    if ($Open) { & $Open } else { [WinVoraTest.Desk]::Key(13) }
    $shown = $false
    for ($try = 0; $try -lt 30 -and -not $shown; $try++) {
        Start-Sleep -Milliseconds 150
        $shown = [bool](@('PrimaryButton', 'SecondaryButton', 'CloseButton') | Where-Object {
            $button = Find-Element $Process.Id AutomationId $_
            $button -and -not $button.Current.IsOffscreen -and $button.Current.Name -notin 'Close', 'Schließen' -or ($button -and (Get-FocusId) -ne $before)
        })
    }
    Start-Sleep -Milliseconds 500
    if (-not $shown -or (Get-FocusId) -eq $before) { Add-Problem "$Name`: Enter does not open it, focus is at $(Get-FocusText)"; return }
    Save-Screenshot "$label-dialog-$Name"
    Test-English ($automation::FromHandle($Handle)) "Dialog $Name"
    $stops = [System.Collections.Generic.List[string]]::new()
    $stops.Add((Get-FocusText))
    foreach ($step in 1..14) {
        [WinVoraTest.Desk]::Key(9)
        Start-Sleep -Milliseconds 60
        try { $info = $automation::FocusedElement.Current } catch { continue }
        $stops.Add((Get-Describe $info))
        if ($info.AutomationId -like 'Nav*Button') { Add-Problem "$Name`: Tab leaves the open dialog to $($info.AutomationId)"; break }
        if (-not $info.Name) { Add-Problem "$Name`: focused element without a name: $(Get-Describe $info), class $($info.ClassName)" }
    }
    Write-Host "  Dialog $Name`: $(($stops | Select-Object -Unique) -join ' > ')"
    [WinVoraTest.Desk]::Key(27)
    Start-Sleep -Milliseconds 900
    Assert-Alive $Process "closing the dialog $Name"
    if ((Get-FocusId) -ne $before) { Add-Problem "$Name`: after Escape the focus is at $(Get-FocusText) instead of $describe" }
}

function Open-Page([System.Diagnostics.Process]$Process, [string]$Name) {
    Invoke-Element (Find-Element $Process.Id AutomationId "Nav${Name}Button")
    Start-Sleep -Milliseconds 1500
}

# "PC care" deletes files, so only build machines confirm it.
function Test-Care([System.Diagnostics.Process]$Process) {
    if ($env:GITHUB_ACTIONS -ne 'true') { return }
    $old = Join-Path ([System.IO.Path]::GetTempPath()) 'winvora-care-old.bin'
    $new = Join-Path ([System.IO.Path]::GetTempPath()) 'winvora-care-new.bin'
    foreach ($file in $old, $new) { [System.IO.File]::WriteAllBytes($file, [byte[]]::new(5MB)) }
    [System.IO.File]::SetCreationTimeUtc($old, [DateTime]::UtcNow.AddDays(-30))
    [System.IO.File]::SetLastWriteTimeUtc($old, [DateTime]::UtcNow.AddDays(-30))
    Invoke-Element (Find-Element $Process.Id AutomationId DashCareButton)
    # The search for program updates can take a while on a fresh machine.
    $start = Wait-Until 'the PC care dialog' 120 { Find-Element $Process.Id AutomationId PrimaryButton }
    Start-Sleep -Milliseconds 700
    Save-Screenshot "$label-dialog-care"
    $window = $automation::FromHandle($Process.MainWindowHandle)
    Test-English $window 'Dialog care'
    $boxes = @($window.FindAll('Descendants', [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, [System.Windows.Automation.ControlType]::CheckBox)))
    Write-Host "  PC care offers: $($boxes.Current.Name -join ' | ')"
    foreach ($box in $boxes | Where-Object { $_.Current.Name -match 'Update|Papierkorb|Recycle' }) {
        $toggle = $box.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
        if ($box.Current.Name -match 'Papierkorb|Recycle' -and $toggle.Current.ToggleState -eq 'On') { Add-Problem 'care: the recycle bin is ticked from the start' }
        if ($toggle.Current.ToggleState -eq 'On') { $toggle.Toggle() }
    }
    Invoke-Element $start
    for ($try = 0; $try -lt 60 -and (Test-Path $old); $try++) { Start-Sleep -Milliseconds 500 }
    Start-Sleep -Seconds 2
    Assert-Alive $Process 'PC care'
    if (Test-Path $old) { Add-Problem 'care: the old temporary file is still there' }
    if (-not (Test-Path $new)) { Add-Problem 'care: a new temporary file was deleted' }
    Save-Screenshot "$label-care-done"
}

function Test-Dialogs([System.Diagnostics.Process]$Process, [string]$Entry) {
    $id = $Process.Id
    # For comparison: the same window closed with its close button
    Invoke-Element (Find-Element $id AutomationId NavSettingsButton)
    $window = Wait-Until 'the Settings window' 15 { Get-SideWindow $Process }
    Start-Sleep -Milliseconds 1200
    $window.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
    Start-Sleep -Milliseconds 500
    Wait-MainWindow $Process 'Settings closed with the close button'
    foreach ($name in 'Settings', 'Changelog') {
        [void][WinVoraTest.Desk]::SetForegroundWindow($Process.MainWindowHandle)
        $opener = Find-Element $id AutomationId "Nav${name}Button"
        $opener.SetFocus()
        Start-Sleep -Milliseconds 300
        [WinVoraTest.Desk]::Key(13)
        $window = Wait-Until "the $name window" 15 { Get-SideWindow $Process }
        Start-Sleep -Milliseconds 1200
        $handle = [IntPtr]$window.Current.NativeWindowHandle
        Write-Host "  $name opens with the focus on $(Get-FocusText)"
        Save-Screenshot "$label-window-$name"
        Test-Window $Process "$Entry $name" $handle
        Test-Keyboard $Process $name $handle 80
        if ($name -eq 'Settings') {
            Save-Screenshot "$label-window-$name-after-tab"
            $reset = $window.FindAll('Descendants', [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)) |
                Where-Object { $_.Current.Name -in 'Einstellungen zurücksetzen', 'Reset settings' } | Select-Object -First 1
            Test-Dialog $Process 'reset-settings' $reset $null $handle
            if (-not (Get-SideWindow $Process)) { Add-Problem 'Escape in a dialog also closes the settings window'; continue }
        }
        [WinVoraTest.Desk]::Key(27)
        Start-Sleep -Milliseconds 1000
        Assert-Alive $Process "closing $name with Escape"
        Wait-MainWindow $Process "$name closed with Escape"
        if (Get-SideWindow $Process) {
            Add-Problem "$name`: Escape does not close the window"
            $window.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
            Start-Sleep -Milliseconds 800
        }
        elseif ((Get-FocusText) -notlike "*Nav${name}Button*") { Add-Problem "$name`: after closing the focus is at $(Get-FocusText)" }
    }
    Open-Page $Process Overview
    Test-Dialog $Process 'customize' (Find-Element $id AutomationId DashboardCustomizeHeaderButton)
    Test-Care $Process
    Open-Page $Process Overview
    # Moving a card rebuilds the rows, the focus has to stay on the same arrow of the same card.
    $opener = Find-Element $id AutomationId DashboardCustomizeHeaderButton
    $opener.SetFocus()
    [WinVoraTest.Desk]::Key(13)
    $names = if ($Language -eq 'en') { 'Move CPU up', 'Move CPU down' } else { 'CPU nach oben verschieben', 'CPU nach unten verschieben' }
    foreach ($arrow in $names) {
        $button = Wait-Until "the button '$arrow'" 10 { Find-Element $id Name $arrow }
        Start-Sleep -Milliseconds 400
        $button.SetFocus()
        $place = $button.Current.BoundingRectangle.Y
        [WinVoraTest.Desk]::Key(13)
        Start-Sleep -Milliseconds 700
        $now = Find-Element $id Name $arrow
        if ($now.Current.BoundingRectangle.Y -eq $place) { Add-Problem "customize: '$arrow' does not move the card" }
        if ((Get-FocusText) -notlike "*'$arrow'*") { Add-Problem "customize: after '$arrow' the focus is at $(Get-FocusText)" }
    }
    [WinVoraTest.Desk]::Key(27)
    Start-Sleep -Milliseconds 900
    Test-Dialog $Process 'search' (Find-Element $id AutomationId NavSearchButton)
    Test-Dialog $Process 'search-shortcut' (Find-Element $id AutomationId NavOverviewButton) { [WinVoraTest.Desk]::Chord(17, 75) }
    Test-Dialog $Process 'contact' (Find-Element $id AutomationId NavContactButton)
    Open-Page $Process System
    Test-Dialog $Process 'report' (Find-Element $id AutomationId PcReportButton)
    Open-Page $Process Processes
    Start-Sleep -Seconds 2
    Test-Dialog $Process 'process' (Find-Element $id Name 'Details: explorer')
    Open-Page $Process Uninstall
    Start-Sleep -Milliseconds 1200
    Test-Dialog $Process 'export' (Find-Element $id AutomationId UninstallExportButton) { [WinVoraTest.Desk]::Key(13); Start-Sleep -Milliseconds 700; Save-Screenshot "$label-export-menu"; [WinVoraTest.Desk]::Key(13) }
    if ($env:GITHUB_ACTIONS -eq 'true') {
        $box = $automation::FromHandle($Process.MainWindowHandle).FindAll('Descendants', [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, [System.Windows.Automation.ControlType]::CheckBox)) | Select-Object -First 1
        $box.SetFocus()
        [WinVoraTest.Desk]::Key(32)
        Start-Sleep -Milliseconds 500
        Test-Dialog $Process 'uninstall-selected' (Find-Element $id AutomationId UninstallSelectedButton)
    }
}

# ---- Preparation ----
New-Item -ItemType Directory -Force $work | Out-Null
$total = [System.Diagnostics.Stopwatch]::StartNew()
if (-not $SkipBuild) {
    dotnet publish "$root\WinVora.csproj" -c Release -r win-x64 --self-contained true -p:WindowsAppSDKSelfContained=true `
        -p:WinVoraUpdateTest=true -p:Version=0.0.1 --artifacts-path "$work\build" -o "$work\publish" -v quiet -nologo
    if ($LASTEXITCODE -ne 0) { throw 'Building the test edition failed.' }
    Write-Host ("Built after {0:N0} s." -f $total.Elapsed.TotalSeconds)
}
$env:WINVORA_UPDATE_TEST_DATA = $dataDirectory
$env:WINVORA_UPDATE_TEST_FEED = 'http://localhost:9/'
$accessibility = 'HKCU:\Software\Microsoft\Accessibility'
$previousText = (Get-ItemProperty $accessibility -ErrorAction SilentlyContinue).TextScaleFactor
Write-Host "Resolution: $([WinVoraTest.Desk]::Resolution(1920, 1080))"
try {
    if ($TimeUninstall) {
        $firstProgram = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' -ErrorAction SilentlyContinue |
            Where-Object { $_.DisplayName -and $_.UninstallString -and $_.SystemComponent -ne 1 -and -not $_.ReleaseType } | Sort-Object { $_.DisplayName.ToUpperInvariant() }
        Write-Host "Programs: $(@($firstProgram.DisplayName).Count)"
        $name = @($firstProgram)[0].DisplayName
        $process = Start-Edition 1920 1032
        Start-Sleep -Seconds 8
        $times = foreach ($round in 1..6) {
            $watch = [System.Diagnostics.Stopwatch]::StartNew()
            Invoke-Element (Find-Element $process.Id AutomationId NavUninstallButton)
            while ($watch.Elapsed.TotalSeconds -lt 30 -and -not (Find-Element $process.Id Name $name)) { Start-Sleep -Milliseconds 5 }
            [int]$watch.ElapsedMilliseconds
            Start-Sleep -Milliseconds 2500
            Invoke-Element (Find-Element $process.Id AutomationId NavOverviewButton)
            Start-Sleep -Milliseconds 1200
        }
        Write-Host "UNINSTALL first card '$name' after ms: $($times -join ', ')"
        Get-Content (Join-Path $dataDirectory 'log.txt') | Where-Object { $_ -match 'Programmliste' } | Write-Host
        Stop-TestProcess
    }
    foreach ($entry in $Layout) {
        $scale, $text, $size = $entry -split '/'
        $width, $height = $size -split 'x' | ForEach-Object { [int]$_ }
        $label = $entry -replace '[/]', '-'
        $scaled = [WinVoraTest.Desk]::Scale([int]$scale)
        New-Item -Path $accessibility -Force -ErrorAction SilentlyContinue | Out-Null
        Set-ItemProperty $accessibility -Name TextScaleFactor -Value ([int]$text) -Type DWord
        Start-Sleep -Milliseconds 1500
        $process = Start-Edition $width $height
        $dpi = [WinVoraTest.Desk]::GetDpiForWindow($process.MainWindowHandle)
        Write-Host "Layout: scale $scale % ($scaled, $dpi dpi), text $text %, window $size"
        if ($dpi -ne [int]$scale * 96 / 100) { Add-Problem "$entry`: the display scale could not be set" }
        foreach ($name in $(if (-not $SkipPages) { $Page })) {
            Test-Mouse $process $name "$entry $name"
            Test-Window $process "$entry $name"
            Save-Screenshot ("$label-$name" -replace ':', '-')
            if ($entry -eq $Layout[0] -and -not $SkipKeyboard) { Test-Keyboard $process $name }
        }
        if ($Dialogs) { Test-Dialogs $process $entry; Stop-TestProcess; continue }
        if ($entry -eq $Layout[0] -and -not $SkipKeyboard) {
            Invoke-Element (Find-Element $process.Id AutomationId NavOverviewButton)
            Start-Sleep -Milliseconds 800
            $card = Find-Element $process.Id Name 'Speicher öffnen'
            if ($card) { $card.SetFocus(); Start-Sleep -Milliseconds 200; [WinVoraTest.Desk]::Key(13); Start-Sleep -Milliseconds 900 }
            if (-not (Find-Element $process.Id AutomationId NavCleanerButton).Current.ItemStatus) { Add-Problem 'Enter on the storage card of the dashboard does not open the page' }
        }
        foreach ($name in 'Settings', 'Changelog') {
            Invoke-Element (Find-Element $process.Id AutomationId "Nav${name}Button")
            Start-Sleep -Milliseconds 1200
        }
        Save-Screenshot "$label-windows"
        if ($process.HasExited) { throw 'WinVora closed unexpectedly.' }
        Stop-TestProcess
    }
}
finally {
    Stop-TestProcess
    [void][WinVoraTest.Desk]::Scale(100)
    if ($previousText) { Set-ItemProperty $accessibility -Name TextScaleFactor -Value $previousText -Type DWord }
    else { Remove-ItemProperty $accessibility -Name TextScaleFactor -ErrorAction SilentlyContinue }
    Remove-Item Env:WINVORA_UPDATE_TEST_DATA, Env:WINVORA_UPDATE_TEST_FEED -ErrorAction SilentlyContinue
}
Write-Host ("{0} problems, {1:N0} s." -f $problems.Count, $total.Elapsed.TotalSeconds)
if ($problems.Count -gt 0 -and -not $ReportOnly) { throw 'The layout test found problems.' }
