# Checks where the reading scroller ends up after mode / column / chapter changes:
# chapter change and reading-mode change go back to the top, column-count change
# (1-4) keeps the verse that was on screen. ASCII only (PowerShell 5.1 parses .ps1
# as ANSI), so the long chapter is passed in from the command line.
param([Parameter(Mandatory = $true)][string]$Reference)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$exe = Join-Path $root 'bin\LikeJ.Bibles.exe'
if (-not (Test-Path $exe)) { throw "Missing $exe - run tests\tools\publish.ps1 first." }

$settingsPath = Join-Path $env:LOCALAPPDATA 'LikeJ\Bibles\settings.json'
$backup = Join-Path $env:TEMP 'likej-scroll-settings-backup.json'
if (Test-Path $settingsPath) { Copy-Item $settingsPath $backup -Force }
Remove-Item $settingsPath -ErrorAction SilentlyContinue

function Find-ById($window, [string]$id) {
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function Wait-Window([int]$processId) {
    $desktop = [System.Windows.Automation.AutomationElement]::RootElement
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $processId)
    for ($i = 0; $i -lt 100; $i++) {
        $window = $desktop.FindFirst([System.Windows.Automation.TreeScope]::Children, $cond)
        if ($window) { return $window }
        Start-Sleep -Milliseconds 200
    }
    throw 'Window did not appear.'
}

function Invoke-Element($element) {
    $element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 700
}

function Get-Scroll($window) {
    $scroller = Find-ById $window 'ReadingScroller'
    if (-not $scroller) { throw 'ReadingScroller not found.' }
    return $scroller.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
}

function Show-Percent($window, [string]$label) {
    $percent = [int](Get-Scroll $window).Current.VerticalScrollPercent
    $meaning = if ($percent -le 0) { 'top' } else { "offset $percent%" }
    "${label}: $percent ($meaning)"
}

function Scroll-Down($window, [int]$percent) {
    try { (Get-Scroll $window).SetScrollPercent(-1, $percent) } catch { }
    Start-Sleep -Milliseconds 400
}

$env:LIKEJ_BIBLES_REFERENCE = $Reference
$proc = Start-Process -FilePath $exe -PassThru
try {
    $window = Wait-Window $proc.Id
    "Loaded: $Reference"
    Show-Percent $window 'Start'

    Scroll-Down $window 100
    Show-Percent $window 'Scrolled to bottom'

    Invoke-Element (Find-ById $window 'SingleModeButton')
    Show-Percent $window 'After switching to single (expect kept)'

    Scroll-Down $window 60
    Show-Percent $window 'Scrolled again'

    Invoke-Element (Find-ById $window 'NextChapterButton')
    Show-Percent $window 'After next chapter (expect top)'

    Scroll-Down $window 50
    Invoke-Element (Find-ById $window 'FreeModeButton')
    'After switching to free: ReadingScroller is collapsed, each column has its own bar'

    Invoke-Element (Find-ById $window 'CompareModeButton')
    Show-Percent $window 'After switching back to compare (expect top)'
}
finally {
    Remove-Item Env:\LIKEJ_BIBLES_REFERENCE -ErrorAction SilentlyContinue
    if ($proc -and -not $proc.HasExited) { $proc.CloseMainWindow() | Out-Null; $proc.WaitForExit(10000) | Out-Null }
    Remove-Item $settingsPath -ErrorAction SilentlyContinue
    if (Test-Path $backup) { Copy-Item $backup $settingsPath -Force; Remove-Item $backup }
}
