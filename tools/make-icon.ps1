# Genera el logo de Nectarinia: silueta de suimanga (Nectarinia famosa) sobre verde malaquita,
# con una gota de nectar rosa (protea).
# Salida: src\Nectarinia\Assets\nectarinia.ico (16-256 px), src\Nectarinia\Assets\logo-64.png y docs\logo.png
Add-Type -AssemblyName PresentationCore, WindowsBase
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..'
$assets = Join-Path $root 'src\Nectarinia\Assets'
$docs = Join-Path $root 'docs'
New-Item -ItemType Directory -Force $assets, $docs | Out-Null

# Geometria en una cuadricula de 256x256
$bird = 'M164,81 C188,72 210,76 224,92 C208,82 188,82 171,92 C176,122 164,150 140,166 C122,178 104,180 90,176 L30,212 L89,165 C84,136 106,116 118,100 C124,78 150,66 164,81 Z'
$wing = 'M122,106 C140,112 148,138 134,158 C122,172 106,174 92,170 C98,148 106,124 122,106 Z'
$drop = 'M228,106 C232,113 234,117 234,120 A6,6 0 0 1 222,120 C222,117 224,113 228,106 Z'

function New-Color([string]$hex) { [System.Windows.Media.ColorConverter]::ConvertFromString($hex) }
function New-Brush([string]$hex) { New-Object System.Windows.Media.SolidColorBrush (New-Color $hex) }

function New-LogoPng([int]$size) {
    $dv = New-Object System.Windows.Media.DrawingVisual
    $dc = $dv.RenderOpen()
    $s = $size / 256.0
    $dc.PushTransform((New-Object System.Windows.Media.ScaleTransform $s, $s))

    $tile = New-Object System.Windows.Media.LinearGradientBrush
    $tile.StartPoint = '0,0'; $tile.EndPoint = '1,1'
    $tile.GradientStops.Add((New-Object System.Windows.Media.GradientStop (New-Color '#2EE6A6'), 0))
    $tile.GradientStops.Add((New-Object System.Windows.Media.GradientStop (New-Color '#0B9E78'), 0.55))
    $tile.GradientStops.Add((New-Object System.Windows.Media.GradientStop (New-Color '#0C5E6E'), 1))
    $dc.DrawRoundedRectangle($tile, $null, (New-Object System.Windows.Rect 8, 8, 240, 240), 56, 56)

    $dc.DrawGeometry([System.Windows.Media.Brushes]::White, $null, [System.Windows.Media.Geometry]::Parse($bird))
    $dc.DrawGeometry((New-Brush '#460B7E68'), $null, [System.Windows.Media.Geometry]::Parse($wing))
    $dc.DrawEllipse((New-Brush '#0B6E5E'), $null, (New-Object System.Windows.Point 151, 84), 5, 5)
    if ($size -ge 32) { $dc.DrawGeometry((New-Brush '#F9A8D4'), $null, [System.Windows.Media.Geometry]::Parse($drop)) }

    $dc.Pop(); $dc.Close()
    $rtb = New-Object System.Windows.Media.Imaging.RenderTargetBitmap $size, $size, 96, 96, ([System.Windows.Media.PixelFormats]::Pbgra32)
    $rtb.Render($dv)
    $enc = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $enc.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($rtb))
    $ms = New-Object System.IO.MemoryStream
    $enc.Save($ms)
    return , $ms.ToArray()
}

$sizes = 256, 64, 48, 32, 24, 16
$pngs = @()
foreach ($sz in $sizes) { $pngs += , (New-LogoPng $sz) }
[System.IO.File]::WriteAllBytes((Join-Path $assets 'logo-64.png'), $pngs[1])
[System.IO.File]::WriteAllBytes((Join-Path $docs 'logo.png'), $pngs[0])

# ICO con entradas PNG
$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]; $dim = if ($sz -ge 256) { 0 } else { $sz }
    $w.Write([byte]$dim); $w.Write([byte]$dim); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $assets 'nectarinia.ico'), $out.ToArray())
Write-Host "Logo generado en $assets y $docs"
