# Reports which characters in the Bible text files are missing from the fonts the app uses,
# so a version-specific glyph problem shows up before a reader sees a tofu box.
# ASCII only (Windows PowerShell 5.1 parses .ps1 as ANSI).
param(
    [string]$Limit = '30'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$dataDir = Get-ChildItem (Join-Path $root 'data') -Directory | Select-Object -First 1
if (-not $dataDir) { throw 'No data directory.' }

$fonts = [ordered]@{
    'Noto Serif TC'     = Join-Path $env:WINDIR 'Fonts\NotoSerifTC-VF.ttf'
    'Open Han Bible TC' = Join-Path $env:LOCALAPPDATA 'Microsoft\Windows\Fonts\Open Han Bible TC-2024.09.10.ttf'
    'JhengHei UI'       = Join-Path $env:WINDIR 'Fonts\msjh.ttc'
}

$maps = @{}
foreach ($name in $fonts.Keys) {
    $path = $fonts[$name]
    if (-not (Test-Path $path)) {
        "font: $name -> MISSING $path"
        continue
    }
    $glyph = New-Object Windows.Media.GlyphTypeface (New-Object Uri $path)
    $maps[$name] = $glyph.CharacterToGlyphMap
    "font: $name -> $($maps[$name].Count) chars"
}

function Get-CodePoints([string]$text) {
    $set = New-Object 'System.Collections.Generic.HashSet[int]'
    $i = 0
    while ($i -lt $text.Length) {
        $code = [char]::ConvertToUtf32($text, $i)
        if ($code -ge 0x20 -and $code -ne 0x7F) { [void]$set.Add($code) }
        if ([char]::IsHighSurrogate($text[$i]) -and ($i + 1) -lt $text.Length) { $i += 2 } else { $i += 1 }
    }
    return $set
}

function Format-Points($points) {
    return ($points | ForEach-Object { 'U+{0:X4}' -f [int]$_ }) -join ' '
}

$chain = @($maps.Keys)
$all = New-Object 'System.Collections.Generic.HashSet[int]'
$perVersion = @{}

foreach ($version in $dataDir.GetDirectories()) {
    $versionChars = New-Object 'System.Collections.Generic.HashSet[int]'
    foreach ($file in $version.GetFiles('*.txt')) {
        $text = [IO.File]::ReadAllText($file.FullName, [Text.Encoding]::UTF8)
        foreach ($code in (Get-CodePoints $text)) { [void]$versionChars.Add([int]$code) }
    }
    $perVersion[$version.Name] = $versionChars
    foreach ($code in $versionChars) { [void]$all.Add($code) }
}

"unique characters: $($all.Count)"

foreach ($name in $chain) {
    $missing = @($all | Where-Object { -not $maps[$name].ContainsKey($_) })
    "missing in ${name}: $($missing.Count)"
    if ($missing.Count -gt 0 -and [int]$Limit -gt 0) {
        '  ' + (Format-Points ($missing | Sort-Object | Select-Object -First ([int]$Limit)))
    }
}

"--- versions not fully covered by the fallback chain ($($chain -join ' > ')) ---"
foreach ($version in $perVersion.Keys | Sort-Object) {
    $chars = $perVersion[$version]
    $uncovered = @($chars | Where-Object {
            $code = $_
            -not ($chain | Where-Object { $maps[$_].ContainsKey($code) })
        })
    $where = if ($uncovered.Count -eq 0) { 'ok' } else { Format-Points ($uncovered | Sort-Object) }
    "{0,-12} chars {1,5}   uncovered {2,3}   {3}" -f $version, $chars.Count, $uncovered.Count, $where
}
