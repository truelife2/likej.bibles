# Opens the version dropdown with UIAutomation, parks the real mouse on an item and grabs the
# screen, so hover feedback inside the popup can be judged from a picture.
# ASCII only (Windows PowerShell 5.1 parses .ps1 as ANSI).
param(
    [string]$Tag = 'dropdown',
    [int]$ItemIndex = 2
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms

# Real mouse clicks: UIA ExpandCollapsePattern.Expand() on our templated ComboBox
# silently does nothing on this machine, while a physical click always works.
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class Mouse {
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, IntPtr extra);
    public static void Click(int x, int y) {
        SetCursorPos(x, y);
        System.Threading.Thread.Sleep(120);
        mouse_event(0x0002, 0, 0, 0, IntPtr.Zero);
        mouse_event(0x0004, 0, 0, 0, IntPtr.Zero);
    }
}
'@

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$exe = Join-Path $root 'bin\LikeJ.Bibles.exe'
if (-not (Test-Path $exe)) { throw "Missing $exe - run tests\tools\publish.ps1 first." }

$outDir = Join-Path (Join-Path $root 'tests\artifacts') 'screenshots'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

function Find-ById($window, [string]$id) {
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

$tempSettings = Join-Path $env:TEMP 'likej-ui-dropdown-settings.json'
if (Test-Path $tempSettings) { Remove-Item $tempSettings -Force }
$env:LIKEJ_BIBLES_SETTINGS = $tempSettings
$env:LIKEJ_BIBLES_SEARCH = ''
$env:LIKEJ_BIBLES_MODE = ''

$proc = Start-Process -FilePath $exe -PassThru
$pointer = [System.Windows.Forms.Cursor]::Position
try {
    $desktop = [System.Windows.Automation.AutomationElement]::RootElement
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $proc.Id)
    $window = $null
    for ($i = 0; $i -lt 100 -and -not $window; $i++) {
        $window = $desktop.FindFirst([System.Windows.Automation.TreeScope]::Children, $cond)
        if (-not $window) { Start-Sleep -Milliseconds 200 }
    }
    if (-not $window) { throw 'Window did not appear.' }

    $picker = $null
    for ($i = 0; $i -lt 60 -and -not $picker; $i++) {
        $picker = Find-ById $window 'LeftVersionPicker'
        if (-not $picker) { Start-Sleep -Milliseconds 200 }
    }
    if (-not $picker) { throw 'LeftVersionPicker not found.' }

    $window.SetFocus()
    Start-Sleep -Milliseconds 400
    $pickerRect = $picker.Current.BoundingRectangle
    [Mouse]::Click([int]($pickerRect.Left + $pickerRect.Width / 2), [int]($pickerRect.Top + $pickerRect.Height / 2))
    Start-Sleep -Milliseconds 800

    $itemCond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::ListItem)
    $items = $null
    for ($i = 0; $i -lt 20; $i++) {
        $items = $picker.FindAll([System.Windows.Automation.TreeScope]::Descendants, $itemCond)
        if ($items.Count -gt $ItemIndex) { break }
        Start-Sleep -Milliseconds 150
    }
    "items: $($items.Count)"
    if ($items.Count -le $ItemIndex) { throw "Not enough items: $($items.Count)" }

    $target = $items[$ItemIndex]
    $rect = $target.Current.BoundingRectangle
    "hovering: $($target.Current.Name) @ $([int]$rect.Left),$([int]$rect.Top) $([int]$rect.Width)x$([int]$rect.Height)"
    [System.Windows.Forms.Cursor]::Position = New-Object System.Drawing.Point(
        [int]($rect.Left + $rect.Width / 2), [int]($rect.Top + $rect.Height / 2))
    Start-Sleep -Milliseconds 700

    $windowRect = $window.Current.BoundingRectangle
    $left = [int]$windowRect.Left
    $top = [int]$windowRect.Top
    $width = [int]$windowRect.Width
    $height = [int]$windowRect.Height

    $bitmap = New-Object System.Drawing.Bitmap $width, $height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CopyFromScreen($left, $top, 0, 0, $bitmap.Size)

    $file = Join-Path $outDir ("{0}-{1:yyyyMMdd-HHmmss}.png" -f $Tag, (Get-Date))
    $bitmap.Save($file, [System.Drawing.Imaging.ImageFormat]::Png)
    $graphics.Dispose()
    $bitmap.Dispose()
    "Saved: $file"
}
finally {
    if ($pointer) { try { [System.Windows.Forms.Cursor]::Position = $pointer } catch { } }
    if ($proc -and -not $proc.HasExited) { $proc.CloseMainWindow() | Out-Null; $proc.WaitForExit(10000) | Out-Null }
}
