# Genera el logo de Nectarinia: silueta de suimanga (Nectarinia famosa) sobre verde malaquita,
# con la banda rosa del pecho.
# Salida: src\Nectarinia\Assets\nectarinia.ico (16-256 px), src\Nectarinia\Assets\logo-64.png y docs\logo.png
Add-Type -AssemblyName PresentationCore, WindowsBase
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..'
$assets = Join-Path $root 'src\Nectarinia\Assets'
$docs = Join-Path $root 'docs'
New-Item -ItemType Directory -Force $assets, $docs | Out-Null

# Geometria en una cuadricula de 256x256: suimanga posado, pico curvo y banda rosa en el pecho
$head = 'M156,64 A28,28 0 1 1 155.9,64 Z'
$beak = 'M178,88 C200,94 218,112 228,142 C214,120 198,108 180,104 Z'
$body = 'M134,82 C108,98 92,132 98,164 C102,182 120,188 136,180 C166,164 184,132 182,100 Z'
$tail = 'M114,170 C96,192 74,210 46,222 C66,202 82,182 98,156 Z'
$wing = 'M148,110 C126,118 108,144 106,174 C130,164 150,140 148,110 Z'
$band = 'M182,104 C182,116 178,128 172,138 C168,128 164,118 160,112 C168,112 176,108 182,104 Z'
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
    foreach ($g in $tail, $body, $head, $beak) { $dc.DrawGeometry($white, $null, [System.Windows.Media.Geometry]::Parse($g)) }
    $dc.DrawGeometry((New-Brush '#3D0B6E5E'), $null, [System.Windows.Media.Geometry]::Parse($wing))
    if ($size -ge 32) { $dc.DrawGeometry((New-Brush '#F472B6'), $null, [System.Windows.Media.Geometry]::Parse($band)) }
    $dc.DrawEllipse((New-Brush '#0B4F45'), $null, (New-Object System.Windows.Point 164, 86), 4.5, 4.5)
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
