param([string]$Tag = 'version-scroll')
# Switching the translation must keep the reading position; only a chapter/book change
# goes back to verse 1. This drives the right-hand version picker with a real mouse.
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

function Chars([int[]]$codes) { -join ($codes | ForEach-Object { [char]$_ }) }
$psalms = Chars 0x8A69, 0x7BC7                       # the book of Psalms
$chapter119 = (Chars 0x7B2C) + ' 119 ' + (Chars 0x7AE0)

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$settings = Join-Path $env:TEMP 'likej-ui-version-scroll-settings.json'
Remove-Item $settings -ErrorAction SilentlyContinue
$env:LIKEJ_BIBLES_SETTINGS = $settings
$env:LIKEJ_BIBLES_REFERENCE = "$psalms 119"
$env:LIKEJ_BIBLES_MODE = 'compare'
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

function Find-ById([string]$id) {
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $win.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
}

function Center($element) {
    $rect = $element.Current.BoundingRectangle
    return @([int]($rect.X + $rect.Width / 2), [int]($rect.Y + $rect.Height / 2))
}

# -1 means "no scrollbar needed" (content fits), which also counts as the top.
function Show-Percent($element) {
    $pattern = $null
    if (-not $element.TryGetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern, [ref]$pattern)) {
        return 'no scroll pattern'
    }
    $percent = $pattern.Current.VerticalScrollPercent
    if ($percent -lt 0) { return '0 (top, nothing to scroll)' }
    return '{0:N1}' -f $percent
}

try {
    $scroller = Find-ById 'ReadingScroller'
    if ($null -eq $scroller) { throw 'ReadingScroller not found' }
    $scroll = $scroller.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
    $scroll.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll, 50)
    Start-Sleep -Milliseconds 700
    Write-Output ('before switching version: ' + (Show-Percent $scroller))

    $picker = Find-ById 'RightVersionPicker'
    if ($null -eq $picker) { throw 'RightVersionPicker not found' }
    $point = Center $picker
    [NativeMouse]::Left($point[0], $point[1])
    Start-Sleep -Milliseconds 700

    $itemCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::ListItem)
    $items = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, $itemCondition)
    $target = $null
    foreach ($item in $items) {
        if ($item.Current.Name -notmatch '2010' -and $item.Current.Name.Length -gt 0 -and $item.Current.IsOffscreen -eq $false) {
            $target = $item
            break
        }
    }
    if ($null -eq $target) { throw 'no dropdown item found' }
    Write-Output ('picking translation: ' + $target.Current.Name)
    $point = Center $target
    [NativeMouse]::Left($point[0], $point[1])
    Start-Sleep -Milliseconds 1200
    Write-Output ('after switching version: ' + (Show-Percent $scroller))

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
