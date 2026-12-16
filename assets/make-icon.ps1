# Crypton Lockout Finder — C + LF monogram, cok boyutlu app.ico (masaüstü kalitesi)
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$icoOut = Join-Path $root 'app.ico'
$pngOut = Join-Path $root 'logo.png'
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256

function Pts($arr) { $arr | ForEach-Object { New-Object System.Drawing.PointF ($_[0]), ($_[1]) } }

function Fill-C($g, $brush) {
    $cPts = Pts @(
        @(188,76), @(156,48), @(100,48), @(56,92), @(56,164), @(100,208), @(156,208), @(188,180),
        @(162,160), @(146,176), @(112,176), @(88,152), @(88,104), @(112,80), @(146,80), @(162,96)
    )
    $g.FillPolygon($brush, [System.Drawing.PointF[]]$cPts)
}

# Geometrik LF (PathFinder PF stili) — bitmap yazi degil
function Fill-LF($g, $brush) {
    # L
    $g.FillRectangle($brush, 108, 114, 10, 40)
    $g.FillRectangle($brush, 108, 144, 22, 10)
    # F
    $g.FillRectangle($brush, 136, 114, 10, 40)
    $g.FillRectangle($brush, 136, 114, 28, 10)
    $g.FillRectangle($brush, 136, 130, 22, 8)
}

function New-Frame([int]$size, [switch]$AsBitmap) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $g.CompositingQuality = 'HighQuality'
    $g.InterpolationMode = 'HighQualityBicubic'
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.ScaleTransform($size / 256.0, $size / 256.0)

    $bg = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#1C1D1F'))
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $r = 28; $d = $r * 2
    $path.AddArc(0, 0, $d, $d, 180, 90); $path.AddArc(256 - $d, 0, $d, $d, 270, 90)
    $path.AddArc(256 - $d, 256 - $d, $d, $d, 0, 90); $path.AddArc(0, 256 - $d, $d, $d, 90, 90)
    $path.CloseFigure(); $g.FillPath($bg, $path)

    $border = New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml('#3A3D42')), 4
    $g.DrawRectangle($border, 14, 14, 228, 228); $border.Dispose()

    $green = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#A6FF00'))
    Fill-C $g $green
    $mark = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#E4E6EA'))
    if ($size -ge 24) { Fill-LF $g $mark } else { Fill-LF $g $green }

    $g.Dispose(); $green.Dispose(); $mark.Dispose(); $bg.Dispose()
    if ($AsBitmap) { return $bmp }
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    return ,$ms.ToArray()
}

$frames = foreach ($sz in $sizes) { ,(New-Frame $sz) }
$fs = [System.IO.File]::Create($icoOut)
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]; $data = $frames[$i]
    $dim = if ($sz -ge 256) { 0 } else { $sz }
    $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32)
    $bw.Write([UInt32]$data.Length); $bw.Write([UInt32]$offset)
    $offset += $data.Length
}
foreach ($data in $frames) { $bw.Write([byte[]]$data) }
$bw.Close()

$logo = New-Frame 256 -AsBitmap
$logo.Save($pngOut, [System.Drawing.Imaging.ImageFormat]::Png)
$logo.Dispose()
Write-Host "Olusturuldu: $icoOut ($((Get-Item $icoOut).Length) byte)"
