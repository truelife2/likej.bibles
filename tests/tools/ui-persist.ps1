# End-to-end check for "remember state on close": drive the real exe with UIAutomation,
# change mode/chapter, close it, then relaunch and read back what it restored.
# ASCII only (Windows PowerShell 5.1 parses .ps1 as ANSI).
param(
    [string]$Tag = 'persist'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$exe = Join-Path $root 'bin\LikeJ.Bibles.exe'
if (-not (Test-Path $exe)) { throw "Missing $exe - run tests\tools\publish.ps1 first." }

$settings = Join-Path $env:LOCALAPPDATA 'LikeJ\Bibles\settings.json'
$backup = "$settings.$Tag.bak"
if (Test-Path $settings) { Copy-Item $settings $backup -Force }

function Find-ById($window, [string]$id) {
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function Find-ByName($window, [string]$name) {
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, $name)
    return $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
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
    Start-Sleep -Milliseconds 400
}

function Read-Reference($window) {
    $box = Find-ById $window 'ReferenceBox'
    if (-not $box) { return '(none)' }
    $pattern = $box.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    return $pattern.Current.Value
}

try {
    if (Test-Path $settings) { Remove-Item $settings -Force }

    # 1. First run: default state, move one chapter forward, switch to a single column, close.
    $proc = Start-Process -FilePath $exe -PassThru
    $window = Wait-Window $proc
    "Start: $(Read-Reference $window)"

    Invoke-Button $window 'NextChapterButton'
    "After next: $(Read-Reference $window)"

    Invoke-Button $window 'SingleModeButton'
    $right = Find-ById $window 'RightVersionPicker'
    "After single: $(Read-Reference $window) / right picker present: $([bool]$right)"

    $rect = $window.Current.BoundingRectangle
    "Window: $([int]$rect.Width)x$([int]$rect.Height) at $([int]$rect.Left),$([int]$rect.Top)"

    $proc.CloseMainWindow() | Out-Null
    $proc.WaitForExit(15000) | Out-Null
    Start-Sleep -Milliseconds 500

    if (-not (Test-Path $settings)) { throw 'settings.json was not written.' }
    '--- settings.json ---'
    [IO.File]::ReadAllText($settings, [Text.Encoding]::UTF8)

    # 2. Second run: everything above should come back.
    $proc = Start-Process -FilePath $exe -PassThru
    $window = Wait-Window $proc
    "Restored reference: $(Read-Reference $window)"
    $right = Find-ById $window 'RightVersionPicker'
    "Restored single column: $(-not [bool]$right)"
    $rect = $window.Current.BoundingRectangle
    "Restored window: $([int]$rect.Width)x$([int]$rect.Height) at $([int]$rect.Left),$([int]$rect.Top)"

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
