# Builds a self-contained "copy the folder and run" package:
#   portable\LikeJ.Bibles\
#     LikeJ.Bibles.exe           single self-contained executable (no .NET install)
#     data\聖經\<version>\*.txt    the nine canonical versions (the 60 MB json cache is excluded)
#     data\次經\*.txt             deuterocanon
#     config\                     created on first close (settings.json)
#
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tests\tools\portable.ps1 [-Output <folder>] [-SkipPublish]
# Save this file as UTF-8 with BOM: Windows PowerShell 5.1 reads .ps1 as UTF-8 only
# when the BOM is present; without it Chinese literals turn into mojibake.
param(
    [string]$Output = '',
    [switch]$SkipPublish
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)

# Rebuild bin first so the package always carries the current executable.
# -SkipPublish is only for checking the folder layout while bin is locked by a running app.
if (-not $SkipPublish) {
    & (Join-Path $PSScriptRoot 'publish.ps1')
    if ($LASTEXITCODE -ne 0) { throw "publish.ps1 failed with exit code $LASTEXITCODE" }
}

$exe = Join-Path $root 'bin\LikeJ.Bibles.exe'
if (-not (Test-Path $exe)) { throw "Missing $exe after publish." }

$dest = if ($Output -ne '') { $Output } else { Join-Path $root 'portable\LikeJ.Bibles' }
if (Test-Path $dest) { Remove-Item $dest -Recurse -Force }

$dataDest = Join-Path $dest 'data'
New-Item -ItemType Directory -Force -Path $dataDest | Out-Null

# Only the exe: settings and data stay outside it, so a copied folder is self-contained.
Copy-Item $exe (Join-Path $dest 'LikeJ.Bibles.exe')

foreach ($name in @('聖經', '次經')) {
    $source = Join-Path $root ('data\' + $name)
    if (-not (Test-Path $source)) { throw "Missing data folder: $source" }

    $target = Join-Path $dataDest $name
    New-Item -ItemType Directory -Force -Path $target | Out-Null

    Get-ChildItem $source -Directory |
        Where-Object { $_.Name -ne 'json' } |
        ForEach-Object { Copy-Item $_.FullName (Join-Path $target $_.Name) -Recurse }

    Get-ChildItem $source -File -Filter *.md |
        ForEach-Object { Copy-Item $_.FullName (Join-Path $target $_.Name) }
}

# A short note for whoever receives the copied folder.
$readme = @'
LikeJ 聖經（可攜版）

1. 直接把整個 LikeJ.Bibles 資料夾複製到別台電腦，雙擊 LikeJ.Bibles.exe 即可。
2. 不必安裝 .NET；經文資料在 data\ 裡，請一起帶走。
3. 朗讀使用該台 Windows 內建的語音。若沒有中文語音，請到
   「Windows 設定 → 時間與語言 → 語音」安裝後重新開啟程式。
4. 設定存在 config\settings.json，關閉程式時自動產生。
'@
[IO.File]::WriteAllText((Join-Path $dest '使用說明.txt'), $readme, (New-Object Text.UTF8Encoding($true)))

$size = (Get-ChildItem $dest -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
Write-Host ("Portable: {0} ({1:N1} MB)" -f $dest, $size)
