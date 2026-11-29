# Captures the published WPF window to a PNG so a design review can look at the real UI.
# The app renders itself into the file (LIKEJ_BIBLES_SCREENSHOT); no screen scraping,
# so it works even when the GPU/DWM refuses PrintWindow.
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tests\tools\screenshot.ps1 [-Tag name] [-Width 1000] [-Height 620] [-Reference "Rev6:9"] [-RightReference "Ps23"] [-Index books|chapters] [-Mode compare|free|single] [-CompareFromColumn 2] [-CompareFromVerse 20] [-Left code] [-Right code] [-Search word] [-CloseSearch] [-Columns 2|3|4] [-Third code] [-Fourth code] [-MarkPanel] [-HideLevels "3,5"] [-Select "5,6"] [-Speech] [-Calendar 1] [-CalendarYear 5734] [-CalendarJump value] [-CalendarJumpMode 0|1|2|3|4] [-CalendarFeasts 5789] [-PersonCard 1656] [-EventCard 1656] [-CalendarPersons 1] [-PersonChart 1] [-PersonEvents 1] [-PersonHistory 1] [-PersonCustom 1] [-CustomEvents 1] [-CustomForm 1] [-CustomEdit 1] [-CustomPersonEvent 1] [-DeleteConfirm 1] [-PersonRead text] [-PersonPeriod period] [-PersonQuery text] [-PersonLifeForm 1] [-PersonLifeEdit 挪亞] [-PersonEventEdit 挪亞] [-WorldEventForm 1] [-SacredEventForm 1] [-Settings file]
# ASCII only (Windows PowerShell 5.1 parses .ps1 as ANSI).
param(
    [string]$Tag = 'app',
    [int]$Width = 0,
    [int]$Height = 0,
    [string]$Reference = '',
    [string]$RightReference = '',
    [string]$Index = '',
    [string]$Mode = '',
    [string]$CompareFromColumn = '',
    [string]$CompareFromVerse = '',
    [string]$Left = '',
    [string]$Right = '',
    [string]$Search = '',
    [string]$Columns = '',
    [string]$Third = '',
    [string]$Fourth = '',
    [switch]$CloseSearch,
    [switch]$MarkPanel,
    [switch]$Speech,
    [string]$HideLevels = '',
    [string]$Select = '',
    [string]$Calendar = '',
    [string]$CalendarYear = '',
    [string]$CalendarJump = '',
    [string]$CalendarJumpMode = '',
    [string]$CalendarFeasts = '',
    [string]$PersonCard = '',
    [string]$EventCard = '',
    [string]$CalendarPersons = '',
    [string]$PersonChart = '',
    [string]$PersonEvents = '',
    [string]$PersonHistory = '',
    [string]$PersonCustom = '',
    [string]$CustomEvents = '',
    [string]$CustomForm = '',
    [string]$CustomEdit = '',
[string]$DeleteConfirm = '',
    [string]$CustomPersonEvent = '',
    [string]$PersonRead = '',
    [string]$PersonPeriod = '',
    [string]$PersonQuery = '',
    [string]$PersonLifeForm = '',
    [string]$PersonLifeEdit = '',
[string]$PersonEventEdit = '',
    [string]$WorldEventForm = '',
    [string]$SacredEventForm = '',
    [string]$Settings = ''
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$exe = Join-Path $root 'bin\LikeJ.Bibles.exe'
if (-not (Test-Path $exe)) { throw "Missing $exe - run tests\tools\publish.ps1 first." }

$outDir = Join-Path (Join-Path $root 'tests\artifacts') 'screenshots'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$file = Join-Path $outDir ('{0}-{1:yyyyMMdd-HHmmss}.png' -f $Tag, (Get-Date))

if ($Reference -ne '') { $env:LIKEJ_BIBLES_REFERENCE = $Reference }
if ($RightReference -ne '') { $env:LIKEJ_BIBLES_RIGHT_REFERENCE = $RightReference }
if ($Width -gt 0) { $env:LIKEJ_BIBLES_WIDTH = "$Width" }
if ($Height -gt 0) { $env:LIKEJ_BIBLES_HEIGHT = "$Height" }
if ($Index -ne '') { $env:LIKEJ_BIBLES_INDEX = $Index }
if ($Mode -ne '') { $env:LIKEJ_BIBLES_MODE = $Mode }
# 自由模式：載好之後以第 N 欄（1 起算）的卷章開一個對照頁籤，可指定捲到第幾節。
if ($CompareFromColumn -ne '') { $env:LIKEJ_BIBLES_COMPARE_FROM_COLUMN = $CompareFromColumn }
if ($CompareFromVerse -ne '') { $env:LIKEJ_BIBLES_COMPARE_FROM_VERSE = $CompareFromVerse }
if ($Left -ne '') { $env:LIKEJ_BIBLES_LEFT = $Left }
if ($Right -ne '') { $env:LIKEJ_BIBLES_RIGHT = $Right }
if ($Search -ne '') { $env:LIKEJ_BIBLES_SEARCH = $Search }
if ($Columns -ne '') { $env:LIKEJ_BIBLES_COLUMNS = $Columns }
if ($Third -ne '') { $env:LIKEJ_BIBLES_THIRD = $Third }
if ($Fourth -ne '') { $env:LIKEJ_BIBLES_FOURTH = $Fourth }
# Search, then close the panel so the reading area fills the frame.
if ($CloseSearch) { $env:LIKEJ_BIBLES_CLOSE_SEARCH = '1' }
# Select verses in the first column (comma separated) to review the selection colour.
if ($Select -ne '') { $env:LIKEJ_BIBLES_SELECT = $Select }
# Open the mark panel before capturing; HideLevels unchecks those levels first.
if ($MarkPanel) { $env:LIKEJ_BIBLES_MARK_PANEL = '1' }
# Start reading aloud before capturing (highlights the spoken verse).
if ($Speech) { $env:LIKEJ_BIBLES_SPEECH = 'play' }
# Open the calendar (six-thousand-year table); CalendarYear jumps to that year's block.
if ($Calendar -ne '') { $env:LIKEJ_BIBLES_CALENDAR = $Calendar }
if ($CalendarYear -ne '') { $env:LIKEJ_BIBLES_CALENDAR_YEAR = $CalendarYear }
if ($CalendarJump -ne '') { $env:LIKEJ_BIBLES_CALENDAR_JUMP = $CalendarJump }
if ($CalendarJumpMode -ne '') { $env:LIKEJ_BIBLES_CALENDAR_JUMP_MODE = $CalendarJumpMode }
# Open the feast card of that Hebrew year (implies the calendar panel).
if ($CalendarFeasts -ne '') {
    $env:LIKEJ_BIBLES_CALENDAR_FEASTS = $CalendarFeasts
    if ($Calendar -eq '') { $env:LIKEJ_BIBLES_CALENDAR = '1' }
}
# Open the calendar person card of that Hebrew year.
if ($PersonCard -ne '') {
    $env:LIKEJ_BIBLES_PERSON_CARD = $PersonCard
    if ($Calendar -eq '') { $env:LIKEJ_BIBLES_CALENDAR = '1' }
}
# Open the calendar event card of that Hebrew year.
if ($EventCard -ne '') {
    $env:LIKEJ_BIBLES_EVENT_CARD = $EventCard
    if ($Calendar -eq '') { $env:LIKEJ_BIBLES_CALENDAR = '1' }
}
if ($HideLevels -ne '') { $env:LIKEJ_BIBLES_HIDE_LEVELS = $HideLevels }
# Open the people list inside the calendar; optionally filter by period/search.
if ($CalendarPersons -ne '') {
    $env:LIKEJ_BIBLES_CALENDAR_PERSONS = $CalendarPersons
    if ($Calendar -eq '') { $env:LIKEJ_BIBLES_CALENDAR = '1' }
}
# Draw the lifespan chart inside the people drawer; implies the calendar panel.
if ($PersonChart -ne '') {
    $env:LIKEJ_BIBLES_PERSON_CHART = $PersonChart
    if ($Calendar -eq '') { $env:LIKEJ_BIBLES_CALENDAR = '1' }
}
# Open the biblical events list or the world history list.
if ($PersonEvents -ne '') {
    $env:LIKEJ_BIBLES_PERSON_EVENTS = $PersonEvents
    if ($Calendar -eq '') { $env:LIKEJ_BIBLES_CALENDAR = '1' }
}
if ($PersonHistory -ne '') {
    $env:LIKEJ_BIBLES_PERSON_HISTORY = $PersonHistory
    if ($Calendar -eq '') { $env:LIKEJ_BIBLES_CALENDAR = '1' }
}
if ($PersonCustom -ne '') {
    $env:LIKEJ_BIBLES_PERSON_CUSTOM = $PersonCustom
    if ($Calendar -eq '') { $env:LIKEJ_BIBLES_CALENDAR = '1' }
}
if ($CustomEvents -ne '') {
    $env:LIKEJ_BIBLES_CUSTOM_EVENTS = $CustomEvents
    if ($PersonCustom -eq '') { $env:LIKEJ_BIBLES_PERSON_CUSTOM = '1' }
    if ($Calendar -eq '') { $env:LIKEJ_BIBLES_CALENDAR = '1' }
}
if ($CustomForm -ne '') {
    $env:LIKEJ_BIBLES_CUSTOM_FORM = $CustomForm
    if ($PersonCustom -eq '') { $env:LIKEJ_BIBLES_PERSON_CUSTOM = '1' }
    if ($Calendar -eq '') { $env:LIKEJ_BIBLES_CALENDAR = '1' }
}
if ($CustomEdit -ne '') {
    $env:LIKEJ_BIBLES_CUSTOM_EDIT = $CustomEdit
    if ($PersonCustom -eq '') { $env:LIKEJ_BIBLES_PERSON_CUSTOM = '1' }
    if ($Calendar -eq '') { $env:LIKEJ_BIBLES_CALENDAR = '1' }
}
if ($CustomPersonEvent -ne '') {
    $env:LIKEJ_BIBLES_CUSTOM_PERSON_EVENT = $CustomPersonEvent
    if ($PersonCustom -eq '') { $env:LIKEJ_BIBLES_PERSON_CUSTOM = '1' }
    if ($Calendar -eq '') { $env:LIKEJ_BIBLES_CALENDAR = '1' }
}
# Open the first matching biblical event and read its whole chapter at the verse.
if ($PersonRead -ne '') { $env:LIKEJ_BIBLES_PERSON_READ = $PersonRead }
if ($PersonPeriod -ne '') { $env:LIKEJ_BIBLES_PERSON_PERIOD = $PersonPeriod }
if ($PersonQuery -ne '') { $env:LIKEJ_BIBLES_PERSON_QUERY = $PersonQuery }
# Open the new/edit forms for a person, a world history event, or a biblical event.
if ($PersonLifeForm -ne '') {
    $env:LIKEJ_BIBLES_PERSON_LIFE_FORM = $PersonLifeForm
    if ($Calendar -eq '') { $env:LIKEJ_BIBLES_CALENDAR = '1' }
}
# Edit an existing person (name) so the form shows that person's events.
if ($PersonLifeEdit -ne '') {
    $env:LIKEJ_BIBLES_PERSON_LIFE_EDIT = $PersonLifeEdit
    if ($Calendar -eq '') { $env:LIKEJ_BIBLES_CALENDAR = '1' }
}
# Open that person's first personal event form: the person field is read-only there.
if ($PersonEventEdit -ne '') {
    $env:LIKEJ_BIBLES_PERSON_EVENT_EDIT = $PersonEventEdit
    if ($Calendar -eq '') { $env:LIKEJ_BIBLES_CALENDAR = '1' }
}
if ($WorldEventForm -ne '') {
    $env:LIKEJ_BIBLES_WORLD_EVENT_FORM = $WorldEventForm
    if ($Calendar -eq '') { $env:LIKEJ_BIBLES_CALENDAR = '1' }
}
if ($DeleteConfirm -ne '') {
    $env:LIKEJ_BIBLES_DELETE_CONFIRM = $DeleteConfirm
    if ($Calendar -eq '') { $env:LIKEJ_BIBLES_CALENDAR = '1' }
    if ($PersonCustom -eq '') { $env:LIKEJ_BIBLES_PERSON_CUSTOM = '1' }
}
if ($SacredEventForm -ne '') {
    $env:LIKEJ_BIBLES_SACRED_EVENT_FORM = $SacredEventForm
    if ($Calendar -eq '') { $env:LIKEJ_BIBLES_CALENDAR = '1' }
}
# Always start from an empty settings file so a review image does not depend on
# whatever tabs the last session left behind (screenshot mode never writes settings).
# Pass -Settings to seed tabs/marks from a prepared file instead.
if ($Settings -ne '') {
    if (-not (Test-Path $Settings)) { throw "Missing settings file: $Settings" }
    $env:LIKEJ_BIBLES_SETTINGS = (Resolve-Path $Settings).Path
} else {
    $env:LIKEJ_BIBLES_SETTINGS = Join-Path $env:TEMP 'likej-screenshot-settings.json'
    if (Test-Path $env:LIKEJ_BIBLES_SETTINGS) { Remove-Item $env:LIKEJ_BIBLES_SETTINGS -Force }
}
$env:LIKEJ_BIBLES_SCREENSHOT = $file

$process = Start-Process -FilePath $exe -PassThru
try {
    # Park the real pointer off the window first: a button sitting under the cursor
    # renders its hover state, which looks like a bogus highlight in the review image.
    Add-Type -AssemblyName System.Windows.Forms
    Add-Type -AssemblyName System.Drawing
    $pointer = [System.Windows.Forms.Cursor]::Position
    $screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    try { [System.Windows.Forms.Cursor]::Position = New-Object System.Drawing.Point(($screen.Right - 1), ($screen.Bottom - 1)) } catch { }

    for ($i = 0; $i -lt 60 -and -not (Test-Path $file); $i++) {
        Start-Sleep -Milliseconds 500
        $process.Refresh()
        if ($process.HasExited -and -not (Test-Path $file)) { throw "App exited before writing $file." }
    }

    if (-not (Test-Path $file)) { throw "Screenshot was not produced: $file" }

    # The file appears as soon as it is created, while the PNG is still being written:
    # wait for the app to shut itself down, otherwise we get a 0-byte half product.
    for ($i = 0; $i -lt 100; $i++) {
        $process.Refresh()
        if ($process.HasExited) { break }
        Start-Sleep -Milliseconds 200
    }

    $length = (Get-Item $file).Length
    if ($length -le 0) { throw "Screenshot is empty: $file" }
}
finally {
    if ($pointer) { try { [System.Windows.Forms.Cursor]::Position = $pointer } catch { } }
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
}

Write-Host "Saved: $file"
