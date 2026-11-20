# Publishes bin\LikeJ.Bibles.exe: self-contained (no .NET runtime required on the
# target machine), single file. The scripture data is NOT copied into bin any more:
# the app resolves <project root>\data (the folder above bin) at runtime, so editing
# the data in the project takes effect immediately and bin stays small.
#
# Save this file as UTF-8 with BOM: Windows PowerShell 5.1 reads .ps1 as UTF-8 only
# when the BOM is present; without it Chinese literals turn into mojibake.
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$bin = Join-Path $root 'bin'
$project = Join-Path $root 'src\LikeJ.Bibles.App\LikeJ.Bibles.App.csproj'

if (Test-Path $bin) { Remove-Item $bin -Recurse -Force }

dotnet publish $project `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -o $bin

if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

# Safety net: drop anything that is not needed at runtime.
Get-ChildItem $bin -Directory | Where-Object { $_.Name -match '^[a-z]{2}(-[A-Za-z]+)?$' } |
    Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
Get-ChildItem $bin -File -Include *.pdb, *.xml | Remove-Item -Force -ErrorAction SilentlyContinue

$size = (Get-ChildItem $bin -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
Write-Host ("Output: {0} ({1:N1} MB)" -f $bin, $size)
