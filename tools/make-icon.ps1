# Genera el logo de Nectarinia: silueta de suimanga (Nectarinia famosa) sobre verde malaquita,
# en vuelo libando una protea rosa.
# Salida: src\Nectarinia\Assets\nectarinia.ico (16-256 px), src\Nectarinia\Assets\logo-64.png y docs\logo.png
Add-Type -AssemblyName PresentationCore, WindowsBase
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..'
$assets = Join-Path $root 'src\Nectarinia\Assets'
$docs = Join-Path $root 'docs'
New-Item -ItemType Directory -Force $assets, $docs | Out-Null

# Geometria en una cuadricula de 256x256: suimanga en vuelo libando una protea
$head   = 'M150,74 A22,22 0 1 1 149.9,74 Z'
$beak   = 'M168,92 C190,98 210,112 224,136 C208,120 190,110 168,106 Z'
$body   = 'M132,90 C108,104 96,132 102,158 C108,176 128,178 144,164 C162,148 172,122 170,104 Z'
$wing   = 'M140,112 C118,88 92,64 52,48 C70,76 90,106 116,136 Z'
$tail   = 'M112,160 C100,184 84,202 58,218 C74,196 88,176 98,152 Z'
$band   = 'M170,104 C170,116 166,128 160,138 C156,128 152,120 148,114 C156,113 164,110 170,104 Z'
$flower = 'M198,136 C198,160 208,176 222,176 C236,176 246,160 246,136 C238,145 230,141 222,130 C214,141 206,145 198,136 Z'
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

    $white = [System.Windows.Media.Brushes]::White
    $pink = New-Brush '#F9A8D4'
    if ($size -ge 32) { $dc.DrawGeometry($pink, $null, [System.Windows.Media.Geometry]::Parse($flower)) }
    $dc.DrawGeometry((New-Brush '#D9FFFFFF'), $null, [System.Windows.Media.Geometry]::Parse($wing))
    foreach ($g in $tail, $body, $head, $beak) { $dc.DrawGeometry($white, $null, [System.Windows.Media.Geometry]::Parse($g)) }
    if ($size -ge 32) { $dc.DrawGeometry((New-Brush '#F472B6'), $null, [System.Windows.Media.Geometry]::Parse($band)) }
    $dc.DrawEllipse((New-Brush '#0B4F45'), $null, (New-Object System.Windows.Point 157, 92), 4, 4)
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
