# End-to-end check for reading tabs: open a second tab, move it elsewhere, switch back and
# forth, close it, then relaunch and confirm the tab set came back from settings.json.
# ASCII only (Windows PowerShell 5.1 parses .ps1 as ANSI).
param(
    [string]$Tag = 'tabs'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$exe = Join-Path $root 'bin\LikeJ.Bibles.exe'
if (-not (Test-Path $exe)) { throw "Missing $exe - run tests\tools\publish.ps1 first." }

$settings = Join-Path $env:LOCALAPPDATA 'LikeJ\Bibles\settings.json'
$backup = "$settings.$Tag.bak"
if (Test-Path $settings) { Copy-Item $settings $backup -Force }

$shotDir = Join-Path (Join-Path $root 'tests\artifacts') 'screenshots'
New-Item -ItemType Directory -Force -Path $shotDir | Out-Null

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
    $processId = $proc.Id
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $processId)
    for ($i = 0; $i -lt 100; $i++) {
        $window = $desktop.FindFirst([System.Windows.Automation.TreeScope]::Children, $cond)
        if ($window) { return $window }
        Start-Sleep -Milliseconds 200
    }
    throw 'Window did not appear.'
}

function Invoke-Button($window, [string]$id) {
    $element = Find-ById $window $id
    if (-not $element) { throw "Button not found: $id" }
    $pattern = $element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    $pattern.Invoke()
    Start-Sleep -Milliseconds 500
}

function Invoke-Element($element) {
    $pattern = $element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    $pattern.Invoke()
    Start-Sleep -Milliseconds 500
}

function Read-Reference($window) {
    $box = Find-ById $window 'ReferenceBox'
    if (-not $box) { return '(none)' }
    $pattern = $box.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    return $pattern.Current.Value
}

function Read-TabTitles($window) {
    $tabs = Find-All-ById $window 'TabTitle'
    $names = @()
    foreach ($tab in $tabs) { $names += $tab.Current.Name }
    return $names
}

function Save-Screen($window, [string]$path) {
    $rect = $window.Current.BoundingRectangle
    $bitmap = New-Object System.Drawing.Bitmap ([int]$rect.Width), ([int]$rect.Height)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CopyFromScreen([int]$rect.Left, [int]$rect.Top, 0, 0, $bitmap.Size)
    $bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $graphics.Dispose()
    $bitmap.Dispose()
}

try {
    if (Test-Path $settings) { Remove-Item $settings -Force }

    # 1. First run: one tab, add a second one and move it to another chapter.
    $proc = Start-Process -FilePath $exe -PassThru
    $window = Wait-Window $proc
    "Start: $(Read-Reference $window) / tabs: $((Read-TabTitles $window) -join ' | ')"

    Invoke-Button $window 'NextChapterButton'
    "After next: $(Read-Reference $window) / tabs: $((Read-TabTitles $window) -join ' | ')"

    Invoke-Button $window 'AddTabButton'
    "After add: $(Read-Reference $window) / tabs: $((Read-TabTitles $window) -join ' | ')"

    Invoke-Button $window 'NextChapterButton'
    "Second tab moved: $(Read-Reference $window) / tabs: $((Read-TabTitles $window) -join ' | ')"

    # 2. Switching tabs must restore each tab's own position.
    $tabs = Find-All-ById $window 'TabTitle'
    Invoke-Element $tabs[0]
    "Back to first tab: $(Read-Reference $window)"

    $tabs = Find-All-ById $window 'TabTitle'
    Invoke-Element $tabs[1]
    "Back to second tab: $(Read-Reference $window)"

    $file = Join-Path $shotDir ("{0}-{1:yyyyMMdd-HHmmss}.png" -f $Tag, (Get-Date))
    Save-Screen $window $file
    "Saved: $file"

    # 3. Closing the active tab falls back to the other one.
    $close = Find-All-ById $window 'TabClose'
    Invoke-Element $close[$close.Count - 1]
    "After close: $(Read-Reference $window) / tabs: $((Read-TabTitles $window) -join ' | ')"

    $proc.CloseMainWindow() | Out-Null
    $proc.WaitForExit(15000) | Out-Null
    Start-Sleep -Milliseconds 500

    if (-not (Test-Path $settings)) { throw 'settings.json was not written.' }
    '--- tabs in settings.json ---'
    $json = [IO.File]::ReadAllText($settings, [Text.Encoding]::UTF8) | ConvertFrom-Json
    "ActiveTab: $($json.ActiveTab) / stored tabs: $(@($json.Tabs).Count)"
    foreach ($tab in $json.Tabs) { "  $($tab.Reference) [$($tab.Mode)] $($tab.LeftVersion)/$($tab.RightVersion) right=$($tab.RightReference)" }

    # 4. Second run: the tab set must come back.
    $proc = Start-Process -FilePath $exe -PassThru
    $window = Wait-Window $proc
    "Restored: $(Read-Reference $window) / tabs: $((Read-TabTitles $window) -join ' | ')"

    $proc.CloseMainWindow() | Out-Null
    $proc.WaitForExit(15000) | Out-Null
}
finally {
    if (Test-Path $backup) {
        Move-Item $backup $settings -Force
    }
    elseif (Test-Path $settings) {
        Remove-Item $settings -Force
    }
}
