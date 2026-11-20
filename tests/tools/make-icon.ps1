# Generates src\LikeJ.Bibles.App\Assets\AppIcon.ico (16/32/48/64/128/256) from vector shapes.
# ASCII only (Windows PowerShell 5.1 parses .ps1 as ANSI).
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$outDir = Join-Path $root 'src\LikeJ.Bibles.App\Assets'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$accent = [System.Drawing.ColorTranslator]::FromHtml('#B4532A')
$paper = [System.Drawing.ColorTranslator]::FromHtml('#FBF8F3')

function New-RoundedRectPath([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = [single]($size * 0.06)
    $body = $size - ($pad * 2)
    $radius = [single]($size * 0.20)
    $path = New-RoundedRectPath $pad $pad $body $body $radius
    $brush = New-Object System.Drawing.SolidBrush $accent
    $g.FillPath($brush, $path)

    # Latin cross in paper color; proportions stay legible down to 16 px.
    $bar = [single]($size * 0.13)
    $verticalX = [single](($size - $bar) / 2)
    $verticalTop = [single]($size * 0.17)
    $verticalHeight = [single]($size * 0.66)
    $horizontalWidth = [single]($size * 0.46)
    $horizontalX = [single](($size - $horizontalWidth) / 2)
    $horizontalY = [single]($size * 0.33)
    $corner = [single]($bar * 0.28)

    $paperBrush = New-Object System.Drawing.SolidBrush $paper
    $vertical = New-RoundedRectPath $verticalX $verticalTop $bar $verticalHeight $corner
    $horizontal = New-RoundedRectPath $horizontalX $horizontalY $horizontalWidth $bar $corner
    $g.FillPath($paperBrush, $vertical)
    $g.FillPath($paperBrush, $horizontal)

    $brush.Dispose()
    $paperBrush.Dispose()
    $vertical.Dispose()
    $horizontal.Dispose()
    $path.Dispose()
    $g.Dispose()
    return $bmp
}

$sizes = @(16, 32, 48, 64, 128, 256)

function Get-IconDibBytes([System.Drawing.Bitmap]$bmp) {
    $w = $bmp.Width
    $h = $bmp.Height
    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter $ms

    # BITMAPINFOHEADER; height is doubled because the entry also carries the AND mask.
    $bw.Write([UInt32]40)
    $bw.Write([Int32]$w)
    $bw.Write([Int32]($h * 2))
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]32)
    $bw.Write([UInt32]0)
    $bw.Write([UInt32]($w * $h * 4))
    $bw.Write([Int32]0)
    $bw.Write([Int32]0)
    $bw.Write([UInt32]0)
    $bw.Write([UInt32]0)

    # Pixel rows are stored bottom-up as BGRA.
    for ($y = $h - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $w; $x++) {
            $c = $bmp.GetPixel($x, $y)
            $bw.Write([Byte]$c.B)
            $bw.Write([Byte]$c.G)
            $bw.Write([Byte]$c.R)
            $bw.Write([Byte]$c.A)
        }
    }

    # AND mask: all zeros (fully opaque), 1 bit per pixel, rows padded to 4 bytes.
    $maskRow = [Math]::Ceiling($w / 32.0) * 4
    $zero = New-Object 'Byte[]' $maskRow
    for ($y = 0; $y -lt $h; $y++) { $bw.Write($zero) }

    $bw.Flush()
    $bytes = $ms.ToArray()
    $bw.Dispose()
    $ms.Dispose()
    return $bytes
}

$entries = @()
foreach ($size in $sizes) {
    $bmp = New-IconBitmap $size
    $entries += , @{ Size = $size; Bytes = (Get-IconDibBytes $bmp) }
    $bmp.Dispose()
}

$icoPath = Join-Path $outDir 'AppIcon.ico'
$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([UInt16]0)              # reserved
$bw.Write([UInt16]1)              # type: icon
$bw.Write([UInt16]$sizes.Count)   # image count

$offset = 6 + (16 * $sizes.Count)
foreach ($entry in $entries) {
    $dim = if ($entry.Size -ge 256) { 0 } else { $entry.Size }
    $bw.Write([Byte]$dim)         # width (0 = 256)
    $bw.Write([Byte]$dim)         # height
    $bw.Write([Byte]0)            # palette
    $bw.Write([Byte]0)            # reserved
    $bw.Write([UInt16]1)          # color planes
    $bw.Write([UInt16]32)         # bits per pixel
    $bw.Write([UInt32]$entry.Bytes.Length)
    $bw.Write([UInt32]$offset)
    $offset += $entry.Bytes.Length
}

foreach ($entry in $entries) { $bw.Write([byte[]]$entry.Bytes) }
$bw.Flush()
$bw.Dispose()
$fs.Dispose()

Write-Host "Saved: $icoPath"
