# Shared helpers for the scripts that drive a WinVora test edition. Dot-source this file.
# The caller sets $testExe, $dataDirectory and, for screenshots, $ScreenshotDirectory.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type -Namespace WinVoraTest -Name Native -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool PrintWindow(System.IntPtr window, System.IntPtr target, uint flags);
'@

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
