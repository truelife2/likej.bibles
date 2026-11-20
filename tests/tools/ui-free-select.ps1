param([string]$Tag = 'free-select')
# Checks that the verse labels of the FREE (per-column) reading mode are selectable,
# and that picking a verse in one column does not clear the other column's pick.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class NativeMouse {
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    public static void Front(IntPtr h) { ShowWindow(h, 9); SetForegroundWindow(h); }
    public const uint LEFTDOWN = 0x0002, LEFTUP = 0x0004;
    public static void Left(int x, int y) {
        SetCursorPos(x, y); System.Threading.Thread.Sleep(120);
        mouse_event(LEFTDOWN, 0, 0, 0, UIntPtr.Zero); mouse_event(LEFTUP, 0, 0, 0, UIntPtr.Zero);
    }
}
"@

# ASCII only: Chinese UI strings are built from code points.
function Chars([int[]]$codes) { -join ($codes | ForEach-Object { [char]$_ }) }
$verseFormat = (Chars 0x7B2C) + ' {0} ' + (Chars 0x7BC0)                # "verse N"
$chipName = Chars 0x8907, 0x88FD, 0x9078, 0x53D6, 0x7684, 0x7D93, 0x6587  # "copy selected"
$bookName = Chars 0x5275, 0x4E16, 0x8A18                                 # Genesis
$twoColumns = (Chars 0x5DF2, 0x9078) + ' 2 ' + (Chars 0x7BC0, 0xFF08) + '2 ' + (Chars 0x6B04, 0xFF09)

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$settings = Join-Path $env:TEMP 'likej-ui-free-select-settings.json'
Remove-Item $settings -ErrorAction SilentlyContinue
$env:LIKEJ_BIBLES_SETTINGS = $settings
$env:LIKEJ_BIBLES_REFERENCE = "$bookName 2"
$env:LIKEJ_BIBLES_MODE = 'free'
$env:LIKEJ_BIBLES_COLUMNS = '2'
Remove-Item Env:LIKEJ_BIBLES_SEARCH -ErrorAction SilentlyContinue

$exe = Join-Path $root 'bin\LikeJ.Bibles.exe'
$proc = Start-Process -FilePath $exe -PassThru
$auto = [System.Windows.Automation.AutomationElement]::RootElement
$byPid = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $proc.Id)
$win = $null
for ($i = 0; $i -lt 60 -and $null -eq $win; $i++) {
    Start-Sleep -Milliseconds 400
    $win = $auto.FindFirst([System.Windows.Automation.TreeScope]::Children, $byPid)
}
if ($null -eq $win) { throw 'window not found' }
[void][NativeMouse]::Front([IntPtr]$win.Current.NativeWindowHandle)
try { $win.SetFocus() } catch { }
Start-Sleep -Milliseconds 1500

function Find-ByName([string]$name) {
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, $name)
    return $win.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
}

# All elements with that name, left to right (one verse label per column).
function Find-AllByName([string]$name) {
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, $name)
    $found = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition)
    $items = @()
    foreach ($element in $found) { $items += $element }
    return ($items | Sort-Object { $_.Current.BoundingRectangle.X })
}

function Center($element) {
    $rect = $element.Current.BoundingRectangle
    return @([int]($rect.X + $rect.Width / 2), [int]($rect.Y + $rect.Height / 2))
}

# The chip's accessible name is static; the count lives in the text inside it.
function Chip-Text($chip) {
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Text)
    $texts = $chip.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition)
    return (-join ($texts | ForEach-Object { $_.Current.Name }))
}

try {
    $leftVerse3 = @(Find-AllByName ($verseFormat -f 3))
    $rightVerse5 = @(Find-AllByName ($verseFormat -f 5))
    if ($leftVerse3.Count -lt 2) { throw 'expected one verse label per column (free mode)' }

    $point = Center $leftVerse3[0]
    [NativeMouse]::Left($point[0], $point[1])
    Start-Sleep -Milliseconds 500
    $chip = Find-ByName $chipName
    Write-Output ('after picking verse 3 in the left column: ' + (Chip-Text $chip))

    $point = Center $rightVerse5[$rightVerse5.Count - 1]
    [NativeMouse]::Left($point[0], $point[1])
    Start-Sleep -Milliseconds 600
    $chip = Find-ByName $chipName
    $summary = Chip-Text $chip
    Write-Output ('after picking verse 5 in the right column: ' + $summary)
    if (-not $summary.StartsWith($twoColumns)) { throw "left column selection was cleared (chip reads: $summary)" }

    Set-Clipboard -Value 'likej-ui-free-select-sentinel'
    $point = Center $chip
    [NativeMouse]::Left($point[0], $point[1])
    Start-Sleep -Milliseconds 800

    $clip = Get-Clipboard -Raw
    if ($clip -eq 'likej-ui-free-select-sentinel') { throw 'copy did not reach the clipboard (clipboard busy?)' }
    $lines = ($clip -split "`r?`n")
    Write-Output ('copied lines: ' + $lines.Count)
    foreach ($line in $lines) { Write-Output ('  ' + $line) }

    $bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bitmap = New-Object System.Drawing.Bitmap $bounds.Width, $bounds.Height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $out = Join-Path $root "tests\artifacts\screenshots\$Tag-$stamp.png"
    $bitmap.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
    $graphics.Dispose()
    $bitmap.Dispose()
    Write-Output ('Saved: ' + $out)
}
finally {
    Start-Sleep -Milliseconds 300
    $proc.CloseMainWindow() | Out-Null
    Start-Sleep -Milliseconds 800
    if (-not $proc.HasExited) { $proc.Kill() }
}
