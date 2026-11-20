param([string]$Tag = 'copy')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class NativeMouse {
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint f, UIntPtr e);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    public static void Front(IntPtr h) { ShowWindow(h, 9); SetForegroundWindow(h); }
    public const uint LEFTDOWN = 0x0002, LEFTUP = 0x0004, RIGHTDOWN = 0x0008, RIGHTUP = 0x0010;
    public const byte SHIFT = 0x10;
    public static void Left(int x, int y) {
        SetCursorPos(x, y); System.Threading.Thread.Sleep(120);
        mouse_event(LEFTDOWN, 0, 0, 0, UIntPtr.Zero); mouse_event(LEFTUP, 0, 0, 0, UIntPtr.Zero);
    }
    public static void Right(int x, int y) {
        SetCursorPos(x, y); System.Threading.Thread.Sleep(120);
        mouse_event(RIGHTDOWN, 0, 0, 0, UIntPtr.Zero); mouse_event(RIGHTUP, 0, 0, 0, UIntPtr.Zero);
    }
    public static void ShiftDown() { keybd_event(SHIFT, 0, 0u, UIntPtr.Zero); }
    public static void ShiftUp() { keybd_event(SHIFT, 0, 0x0002u, UIntPtr.Zero); }
}
"@

# ASCII only: Chinese UI strings are built from code points so this file stays 8-bit safe.
$labelFormat = [string]([char]0x7B2C) + ' {0} ' + [string]([char]0x7BC0)   # "verse N"
$chipName = -join ([char]0x8907, [char]0x88FD, [char]0x9078, [char]0x53D6, [char]0x7684, [char]0x7D93, [char]0x6587)
$bookName = -join ([char]0x5275, [char]0x4E16, [char]0x8A18)               # Genesis

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$settings = Join-Path $env:TEMP 'likej-ui-copy-settings.json'
Remove-Item $settings -ErrorAction SilentlyContinue
$env:LIKEJ_BIBLES_SETTINGS = $settings
$env:LIKEJ_BIBLES_REFERENCE = "$bookName 2"
$env:LIKEJ_BIBLES_MODE = 'compare'
Remove-Item Env:LIKEJ_BIBLES_SEARCH, Env:LIKEJ_BIBLES_COLUMNS -ErrorAction SilentlyContinue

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

function Center($element) {
    $rect = $element.Current.BoundingRectangle
    return @([int]($rect.X + $rect.Width / 2), [int]($rect.Y + $rect.Height / 2))
}

try {
    $first = Find-ByName ($labelFormat -f 3)
    $last = Find-ByName ($labelFormat -f 6)
    if ($null -eq $first -or $null -eq $last) { throw 'verse labels not found' }

    $point = Center $first
    [NativeMouse]::Left($point[0], $point[1])
    Start-Sleep -Milliseconds 400

    $point = Center $last
    [NativeMouse]::ShiftDown()
    [NativeMouse]::Left($point[0], $point[1])
    [NativeMouse]::ShiftUp()
    Start-Sleep -Milliseconds 600

    $chip = Find-ByName $chipName
    if ($null -eq $chip) { throw 'selection chip not found' }
    Write-Output ('chip: found (' + $chip.Current.Name + ')')

    $point = Center $chip
    # Sentinel first: if the app cannot reach the clipboard (another program can hold it),
    # the old text would look like a successful copy.
    Set-Clipboard -Value 'likej-ui-copy-sentinel'
    [NativeMouse]::Left($point[0], $point[1])
    Start-Sleep -Milliseconds 800

    $clip = Get-Clipboard -Raw
    if ($clip -eq 'likej-ui-copy-sentinel') { throw 'copy did not reach the clipboard (clipboard busy?)' }
    $lines = ($clip -split "`r?`n")
    Write-Output ('copied lines: ' + $lines.Count)
    foreach ($line in $lines) { Write-Output ('  ' + $line) }

    $point = Center (Find-ByName ($labelFormat -f 5))
    [NativeMouse]::Right($point[0], $point[1])
    # The popup fades in; capturing too early catches a half-transparent menu.
    Start-Sleep -Milliseconds 1500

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
