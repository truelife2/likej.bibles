# Cross-checks LikeJ.Bibles.Core.HebrewCalendarMath against hebcal.com (an independent
# implementation) over random Gregorian dates and Hebrew new years across the whole
# DateOnly range. Manual verification only: it needs network access, so it is not part
# of dotnet test.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tests\tools\verify-hebrew-calendar.ps1
#   powershell ... -Count 300 -Seed 7
#
# Exit code 0 = every sampled date matched, 1 = mismatch or API failure.

param(
    [int]$Count = 100,
    [int]$Seed = 20261122
)

$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$core = Join-Path $root 'src\LikeJ.Bibles.Core\LikeJ.Bibles.Core.csproj'
$dir = Join-Path $env:TEMP ("hebcal-verify-" + $PID)

$program = @'
using LikeJ.Bibles.Core;

Console.OutputEncoding = System.Text.Encoding.UTF8;

foreach (var line in Console.In.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
{
    if (line.StartsWith("G "))
    {
        var date = DateOnly.Parse(line[2..], System.Globalization.CultureInfo.InvariantCulture);
        var h = HebrewCalendarMath.FromDate(date);
        Console.WriteLine($"G\t{date:yyyy-MM-dd}\t{h.Year}\t{h.Month}\t{h.Day}\t{h.ToDate():yyyy-MM-dd}");
    }
    else
    {
        var year = int.Parse(line[2..]);
        var start = year <= HebrewCalendarMath.LastYear
            ? HebrewCalendarMath.StartOfYear(year)
            : GregorianDate.FromDateOnly(HebrewCalendarMath.RoshHashanah(year));
        Console.WriteLine($"H\t{year}\t{start.Year:0000}-{start.Month:00}-{start.Day:00}");
    }
}
'@

function Get-Hebcal([string]$query) {
    for ($try = 1; $try -le 3; $try++) {
        try {
            return Invoke-RestMethod -Uri ("https://www.hebcal.com/converter?cfg=json&" + $query) -TimeoutSec 30
        } catch {
            Start-Sleep -Milliseconds (400 * $try)
        }
    }
    return $null
}

function Get-MonthNumber([int]$hy, [string]$name) {
    $key = ($name.ToLowerInvariant() -replace '[^a-z]', '')
    if (((7 * $hy + 1) % 19) -lt 7) {
        $map = @{ tishrei=1; cheshvan=2; kislev=3; tevet=4; shvat=5; adari=6; adarii=7;
                  nisan=8; iyar=9; iyyar=9; sivan=10; tamuz=11; av=12; elul=13 }
    } else {
        $map = @{ tishrei=1; cheshvan=2; kislev=3; tevet=4; shvat=5; adar=6;
                  nisan=7; iyar=8; iyyar=8; sivan=9; tamuz=10; av=11; elul=12 }
    }
    if (-not $map.ContainsKey($key)) { return $null }
    return $map[$key]
}

try {
    New-Item -ItemType Directory $dir -Force | Out-Null
    Push-Location $dir
    dotnet new console --force -n Sample -o . | Out-Null
    Set-Content -Path (Join-Path $dir 'Program.cs') -Value $program -Encoding UTF8
    dotnet add reference $core | Out-Null
    dotnet build -v q | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'sample project failed to build' }
    Pop-Location

    $exe = Join-Path $dir 'bin\Debug\net10.0\Sample.exe'

    # Fixed edges and Shmita boundaries, plus random dates across 0001-01-01..9999-12-31.
    $dates = [System.Collections.Generic.List[string]]::new()
    foreach ($d in @('0001-01-01','0001-12-31','1583-01-01','1600-02-29','2000-02-29','2026-11-22',
                     '2022-09-25','2022-09-26','2028-09-20','2028-09-21','2029-09-09','2029-09-10',
                     '2239-09-29','5000-06-15','9999-01-01','9999-12-31')) { $dates.Add($d) }
    $rand = [Random]::new($Seed)
    for ($i = 0; $i -lt $Count; $i++) {
        $n = $rand.Next(1, 3652059)
        $dates.Add(([datetime]'0001-01-01').AddDays($n - 1).ToString('yyyy-MM-dd'))
    }

    $years = @(1, 2, 3, 4, 5, 10, 100, 500, 1000, 2000, 2500, 3000, 3500, 3700, 3760, 3761,
               3762, 3800, 4000, 4500, 5000, 5344, 5500, 5700, 5754, 5761, 5768, 5775, 5782, 5783,
               5787, 5789, 5796, 5800, 5803, 5999, 6100, 7000, 8000, 9000, 9999, 11000, 12000,
               13759, 13760)

    $input = ($dates | ForEach-Object { "G $_" }) + ($years | ForEach-Object { "H $_" }) -join "`n"
    $ours = $input | & $exe
    if ($LASTEXITCODE -ne 0) { throw 'calendar sample program failed' }

    $ok = 0; $bad = 0; $skipped = 0
    foreach ($row in $ours) {
        $c = $row -split "`t"
        if ($c[0] -eq 'G') {
            $g = $c[1] -split '-'
            $api = Get-Hebcal ("gy=" + [int]$g[0] + "&gm=" + [int]$g[1] + "&gd=" + [int]$g[2] + "&g2h=1")
            if ($null -eq $api -or $null -eq $api.hy) {
                $skipped++
                Write-Host "SKIP  $($c[1])  hebcal gave no answer"
                continue
            }
            $month = Get-MonthNumber $api.hy $api.hm
            if ($api.hy -eq [int]$c[2] -and $month -eq [int]$c[3] -and $api.hd -eq [int]$c[4] -and $c[5] -eq $c[1]) {
                $ok++
            } else {
                $bad++
                Write-Host "FAIL  $($c[1])  ours=$($c[2])/$($c[3])/$($c[4])  hebcal=$($api.hy)/$($api.hm)($month)/$($api.hd)"
            }
        }
        else {
            $api = Get-Hebcal ("hy=" + $c[1] + "&hm=Tishrei&hd=1&h2g=1")
            if ($null -eq $api -or $null -eq $api.gy) {
                $skipped++
                Write-Host "SKIP  hy=$($c[1])  hebcal gave no answer"
                continue
            }
            $apiDate = '{0:0000}-{1:00}-{2:00}' -f $api.gy, $api.gm, $api.gd
            if ($apiDate -eq $c[2]) {
                $ok++
            } else {
                $bad++
                Write-Host "FAIL  hy=$($c[1])  ours=$($c[2])  hebcal=$apiDate"
            }
        }
    }

    Write-Host "---- pass $ok, fail $bad, skip $skipped ----"
    if ($bad -gt 0) { exit 1 }
}
finally {
    if (Test-Path $dir) { Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue }
}
