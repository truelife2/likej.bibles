# End-to-end check for drag-reordering reading tabs.
# Opens four tabs with different chapters, drags one to the end, clicks another,
# drags the active tab to the end, then verifies the order and ActiveTab in settings.json.
# ASCII only (Windows PowerShell 5.1 parses .ps1 as ANSI).
param(
    [string]$Tag = 'tab-drag'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class NativeDrag {
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    public const uint LEFTDOWN = 0x0002, LEFTUP = 0x0004;
    public static void Front(IntPtr h) { ShowWindow(h, 9); SetForegroundWindow(h); }
    public static void Drag(int x1, int y1, int x2, int y2) {
        SetCursorPos(x1, y1); System.Threading.Thread.Sleep(250);
        mouse_event(LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
        System.Threading.Thread.Sleep(200);
        for (int i = 1; i <= 12; i++) {
            SetCursorPos(x1 + (x2 - x1) * i / 12, y1 + (y2 - y1) * i / 12);
            System.Threading.Thread.Sleep(70);
        }
        System.Threading.Thread.Sleep(250);
        mouse_event(LEFTUP, 0, 0, 0, UIntPtr.Zero);
        System.Threading.Thread.Sleep(500);
    }
    public static void Click(int x, int y) {
        SetCursorPos(x, y); System.Threading.Thread.Sleep(150);
        mouse_event(LEFTDOWN, 0, 0, 0, UIntPtr.Zero); mouse_event(LEFTUP, 0, 0, 0, UIntPtr.Zero);
        System.Threading.Thread.Sleep(500);
    }
}
"@

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$exe = Join-Path $root 'bin\LikeJ.Bibles.exe'
if (-not (Test-Path $exe)) { throw "Missing $exe - run tests\tools\publish.ps1 first." }

$settings = Join-Path $env:TEMP "likej-$Tag-settings.json"
if (Test-Path $settings) { Remove-Item $settings -Force }
$env:LIKEJ_BIBLES_SETTINGS = $settings

function Find-ById($window, [string]$id) {
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function Find-All-ById($window, [string]$id) {
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $window.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function Wait-Window($proc) {
    $desktop = [System.Windows.Automation.AutomationElement]::RootElement
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $proc.Id)
    for ($i = 0; $i -lt 100; $i++) {
        $window = $desktop.FindFirst([System.Windows.Automation.TreeScope]::Children, $cond)
        if ($window) { return $window }
        Start-Sleep -Milliseconds 200
    }
    throw 'Window did not appear.'
}

function Invoke-ById($window, [string]$id) {
    $el = Find-ById $window $id
    if (-not $el) { throw "Missing $id" }
    $el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 400
}

# The first column's chapter button contains the current chapter number as a Text child.
function Read-Chapter($window) {
    $el = Find-ById $window 'OpenChaptersButton'
    if (-not $el) { return '(none)' }
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Text)
    $text = $el.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
    if ($text) { return $text.Current.Name }
    return $el.Current.Name
}

function Read-Titles($window) {
    $names = @()
    foreach ($tab in (Find-All-ById $window 'TabTitle')) { $names += $tab.Current.Name }
    return $names
}

function Tab-Rect($window, [int]$index) {
    $tabs = Find-All-ById $window 'TabTitle'
    return $tabs[$index].Current.BoundingRectangle
}

function Short($title) { return ($title -replace '^.*?\s', '') }

$proc = Start-Process -FilePath $exe -PassThru
try {
    $window = Wait-Window $proc
    [void][NativeDrag]::Front([IntPtr]$window.Current.NativeWindowHandle)
    Start-Sleep -Milliseconds 600

    # Four tabs: chapters 2, 3, 4, 5; the last one is active.
    Invoke-ById $window 'NextChapterButton'
    Invoke-ById $window 'AddTabButton'
    Invoke-ById $window 'NextChapterButton'
    Invoke-ById $window 'AddTabButton'
    Invoke-ById $window 'NextChapterButton'
    Invoke-ById $window 'AddTabButton'
    Invoke-ById $window 'NextChapterButton'

    $before = Read-Titles $window
    "Before: $($before -join ' | ') / chapter $(Read-Chapter $window)"

    # 1. Drag the first (inactive) tab to the far right: the reading page must not change.
    $first = Tab-Rect $window 0
    $last = Tab-Rect $window 3
    [NativeDrag]::Drag(
        [int]($first.X + $first.Width / 2), [int]($first.Y + $first.Height / 2),
        [int]($last.X + $last.Width + 20), [int]($first.Y + $first.Height / 2))
    $after1 = Read-Titles $window
    "After drag first to end: $($after1 -join ' | ') / chapter $(Read-Chapter $window)"

    # 2. Clicking still switches tabs after a drag (drag must not swallow the click).
    $second = Tab-Rect $window 1
    [NativeDrag]::Click([int]($second.X + $second.Width / 2), [int]($second.Y + $second.Height / 2))
    $clicked = Read-Chapter $window
    "After click second: chapter $clicked"

    # 3. Drag that active tab to the end: it stays active and keeps the same chapter.
    $active = Tab-Rect $window 1
    $lastNow = Tab-Rect $window 3
    [NativeDrag]::Drag(
        [int]($active.X + $active.Width / 2), [int]($active.Y + $active.Height / 2),
        [int]($lastNow.X + $lastNow.Width + 20), [int]($active.Y + $active.Height / 2))
    $after2 = Read-Titles $window
    "After drag active to end: $($after2 -join ' | ') / chapter $(Read-Chapter $window)"

    $proc.CloseMainWindow() | Out-Null
    $proc.WaitForExit(15000) | Out-Null
    Start-Sleep -Milliseconds 600

    if (-not (Test-Path $settings)) { throw 'settings.json was not written.' }
    $json = [IO.File]::ReadAllText($settings, [Text.Encoding]::UTF8) | ConvertFrom-Json
    $stored = @($json.Tabs | ForEach-Object { Short $_.Reference })
    "Stored order: $($stored -join ', ') / ActiveTab: $($json.ActiveTab)"

    if (($stored -join ',') -ne '3,5,2,4') { throw "Unexpected stored order: $($stored -join ',')" }
    if ($json.ActiveTab -ne 3) { throw "Unexpected ActiveTab: $($json.ActiveTab)" }
    'PASS'
}
finally {
    if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force }
    Remove-Item Env:\LIKEJ_BIBLES_SETTINGS -ErrorAction SilentlyContinue
    if (Test-Path $settings) { Remove-Item $settings -Force }
}
