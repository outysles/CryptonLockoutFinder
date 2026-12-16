# logo-drawing.xaml vektorunden cok boyutlu app.ico + logo.png (PathFinder kalitesi)
Add-Type -AssemblyName PresentationCore, PresentationFramework, WindowsBase
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$out = Join-Path $root 'app.ico'
$pngOut = Join-Path $root 'logo.png'
$xaml = [IO.File]::ReadAllText((Join-Path $root 'logo-drawing.xaml'))
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256

$frames = foreach ($sz in $sizes) {
    $drawing = [Windows.Markup.XamlReader]::Parse($xaml)
    $visual = New-Object Windows.Media.DrawingVisual
    $dc = $visual.RenderOpen()
    $dc.PushTransform((New-Object Windows.Media.ScaleTransform ($sz / 256.0), ($sz / 256.0)))
    $dc.DrawDrawing($drawing)
    $dc.Close()
    $rtb = New-Object Windows.Media.Imaging.RenderTargetBitmap $sz, $sz, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32)
    $rtb.Render($visual)
    $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder
    $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($rtb))
    $ms = New-Object IO.MemoryStream
    $enc.Save($ms)
    , $ms.ToArray()
}

$fs = [IO.File]::Create($out)
$bw = New-Object IO.BinaryWriter $fs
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

$drawing256 = [Windows.Markup.XamlReader]::Parse($xaml)
$visual256 = New-Object Windows.Media.DrawingVisual
$dc256 = $visual256.RenderOpen()
$dc256.DrawDrawing($drawing256)
$dc256.Close()
$rtb256 = New-Object Windows.Media.Imaging.RenderTargetBitmap 256, 256, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32)
$rtb256.Render($visual256)
$enc256 = New-Object Windows.Media.Imaging.PngBitmapEncoder
$enc256.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($rtb256))
$fsPng = [IO.File]::Create($pngOut)
$enc256.Save($fsPng)
$fsPng.Close()
Write-Host "Olusturuldu: $out ($((Get-Item $out).Length) byte)"
Write-Host "Olusturuldu: $pngOut"