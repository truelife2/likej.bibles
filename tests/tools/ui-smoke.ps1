# Mouse-path smoke test: drives the published window through UIAutomation
# (next/previous chapter, chapter picker, book picker) and prints the query box
# value after each step, so we know the clicking path really works.
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tests\tools\ui-smoke.ps1
# ASCII only (Windows PowerShell 5.1 parses .ps1 as ANSI).
param(
    [string]$Exe = ''
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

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
if ($Exe -eq '') { $Exe = Join-Path $root 'bin\LikeJ.Bibles.exe' }
if (-not (Test-Path $Exe)) { throw "Missing $Exe - run tests\tools\publish.ps1 first." }

# Clean, throwaway settings: the test must not depend on (or disturb) the
# user's own reading state, and the default start reference is Genesis 1:1-5.
$tempSettings = Join-Path $env:TEMP 'likej-ui-smoke-settings.json'
if (Test-Path $tempSettings) { Remove-Item $tempSettings -Force }
$env:LIKEJ_BIBLES_SETTINGS = $tempSettings
$env:LIKEJ_BIBLES_SEARCH = ''
$env:LIKEJ_BIBLES_MODE = ''
$AE = [Windows.Automation.AutomationElement]
$TS = [Windows.Automation.TreeScope]
$process = Start-Process -FilePath $Exe -PassThru

try {
    $window = $null
    for ($i = 0; $i -lt 60 -and $null -eq $window; $i++) {
        Start-Sleep -Milliseconds 250
        $byPid = New-Object Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $process.Id)
        $window = $AE::RootElement.FindFirst($TS::Children, $byPid)
    }
    if ($null -eq $window) { throw 'Main window not found.' }
    Start-Sleep -Seconds 2

    function Find-ById([string]$id) {
        $c = New-Object Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $id)
        $window.FindFirst($TS::Descendants, $c)
    }

    function Find-Button([string]$name) {
        $byName = New-Object Windows.Automation.PropertyCondition($AE::NameProperty, $name)
        $byType = New-Object Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [Windows.Automation.ControlType]::Button)
        $both = New-Object Windows.Automation.AndCondition($byName, $byType)
        $window.FindFirst($TS::Descendants, $both)
    }

    function Invoke-Button($element, [string]$label) {
        if ($null -eq $element) { throw "Button not found: $label" }
        $element.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
        Start-Sleep -Milliseconds 700
    }

    # Physical click at the element's centre (in screen pixels).
    function Invoke-MouseClick($element, [string]$label) {
        if ($null -eq $element) { throw "Target not found: $label" }
        $rect = $element.Current.BoundingRectangle
        [Mouse]::Click([int]($rect.X + $rect.Width / 2), [int]($rect.Y + $rect.Height / 2))
        Start-Sleep -Milliseconds 500
    }

    function Get-Reference {
        $box = Find-ById 'ReferenceBox'
        $box.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value
    }

    function Get-FirstDocumentText {
        $c = New-Object Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [Windows.Automation.ControlType]::Document)
        $docs = $window.FindAll($TS::Descendants, $c)
        if ($docs.Count -eq 0) { return '(no document)' }
        $range = $docs.Item(0).GetCurrentPattern([Windows.Automation.TextPattern]::Pattern).DocumentRange
        $range.GetText(30)
    }

    Write-Host ("Start:       " + (Get-Reference))

    Invoke-Button (Find-ById 'NextChapterButton') 'NextChapterButton'
    Write-Host ("Next:        " + (Get-Reference))

    Invoke-Button (Find-ById 'NextChapterButton') 'NextChapterButton'
    Write-Host ("Next again:  " + (Get-Reference))

    Invoke-Button (Find-ById 'PreviousChapterButton') 'PreviousChapterButton'
    Write-Host ("Previous:    " + (Get-Reference))

    Invoke-Button (Find-ById 'OpenChaptersButton') 'OpenChaptersButton'
    Invoke-Button (Find-Button '23') 'chapter 23'
    Write-Host ("Chapter 23:  " + (Get-Reference))

    # Version picker: open the dropdown with the mouse pattern, choose the 4th version.
    $beforeText = Get-FirstDocumentText
    $combo = Find-ById 'LeftVersionPicker'
    if ($null -eq $combo) { throw 'LeftVersionPicker not found.' }
    $window.SetFocus()
    Start-Sleep -Milliseconds 200
    Invoke-MouseClick $combo 'version picker'

    $itemCondition = New-Object Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [Windows.Automation.ControlType]::ListItem)
    # The popup is a separate visual tree and sometimes shows up a beat later;
    # poll instead of trusting the first read (this used to report "Versions: 0" at random).
    $items = $null
    for ($try = 0; $try -lt 20; $try++) {
        $items = $combo.FindAll($TS::Descendants, $itemCondition)
        if ($items.Count -gt 0) { break }
        Start-Sleep -Milliseconds 150
    }
    if ($items.Count -eq 0) { $items = $window.FindAll($TS::Descendants, $itemCondition) }
    Write-Host ("Versions:    " + $items.Count)
    if ($items.Count -gt 3) {
        $items.Item(3).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
        Start-Sleep -Milliseconds 900
    }
    try { $combo.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse() } catch { }
    $selection = $combo.GetCurrentPattern([Windows.Automation.SelectionPattern]::Pattern).Current.GetSelection()
    Write-Host ("Version now: " + $selection[0].Current.Name)
    Write-Host ("Ref after:   " + (Get-Reference))
    Write-Host ("Text before: " + $beforeText)
    Write-Host ("Text after:  " + (Get-FirstDocumentText))

    Invoke-Button (Find-ById 'OpenBooksButton') 'OpenBooksButton'
    $close = Find-ById 'CloseIndexButton'
    Write-Host ("Book index:  " + $(if ($null -eq $close) { 'missing' } else { 'open' }))
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
}
