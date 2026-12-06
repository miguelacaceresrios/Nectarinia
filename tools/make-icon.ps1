# Genera el icono de Nectarinia: monograma "N" con el degradado del banner (menta, blanco, rosa)
# sobre una baldosa oscura con brillos suaves.
# Salida: src\Nectarinia\Assets\nectarinia.ico (16-256 px)
param([string]$Preview)
Add-Type -AssemblyName PresentationCore, WindowsBase
$ErrorActionPreference = 'Stop'
$assets = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\src\Nectarinia\Assets'))

function C([string]$h) { [System.Windows.Media.ColorConverter]::ConvertFromString($h) }
function B([string]$h) { New-Object System.Windows.Media.SolidColorBrush (C $h) }
function Stop([string]$h, [double]$o) { New-Object System.Windows.Media.GradientStop (C $h), $o }
function Radial($cx, $cy, $r, [string]$rgb, [int]$alpha) {
    $g = New-Object System.Windows.Media.RadialGradientBrush
    $g.Center = New-Object System.Windows.Point $cx, $cy
    $g.GradientOrigin = $g.Center
    $g.RadiusX = $r; $g.RadiusY = $r
    foreach ($st in @(@(0, 1.0), @(0.35, 0.5), @(0.7, 0.15), @(1, 0))) {
        $g.GradientStops.Add((Stop ('#' + ([int]($alpha * $st[1])).ToString('X2') + $rgb) $st[0]))
    }
    $g
}

# La "N" como geometria, centrada por su caja real (no por las metricas de la fuente).
$face = New-Object System.Windows.Media.FontFamily 'Segoe UI Variable Display'
$tf = New-Object System.Windows.Media.Typeface $face, ([System.Windows.FontStyles]::Normal), ([System.Windows.FontWeights]::Bold), ([System.Windows.FontStretches]::Normal)
$ft = New-Object System.Windows.Media.FormattedText 'N', ([Globalization.CultureInfo]::InvariantCulture), ([System.Windows.FlowDirection]::LeftToRight), $tf, 184, ([System.Windows.Media.Brushes]::White), 1.0
$glyph = $ft.BuildGeometry((New-Object System.Windows.Point 0, 0))
$b = $glyph.Bounds
$glyph.Transform = New-Object System.Windows.Media.TranslateTransform ((256 - $b.Width) / 2 - $b.X), ((256 - $b.Height) / 2 - $b.Y)

$textFill = New-Object System.Windows.Media.LinearGradientBrush
$textFill.StartPoint = '0,0.5'; $textFill.EndPoint = '1,0.5'
$textFill.GradientStops.Add((Stop '#6EE7B7' 0))
$textFill.GradientStops.Add((Stop '#FFFFFF' 0.5))
$textFill.GradientStops.Add((Stop '#F9A8D4' 1))

function New-IconPng([int]$size) {
    $dv = New-Object System.Windows.Media.DrawingVisual
    $dc = $dv.RenderOpen()
    $s = $size / 256.0
    $dc.PushTransform((New-Object System.Windows.Media.ScaleTransform $s, $s))
    $tile = New-Object System.Windows.Rect 8, 8, 240, 240
    $dc.PushClip((New-Object System.Windows.Media.RectangleGeometry $tile, 56, 56))
    $dc.DrawRectangle((B '#0C1311'), $null, $tile)
    $dc.DrawRectangle((Radial 0.1 0.05 0.85 '10B981' 0x70), $null, $tile)
    $dc.DrawRectangle((Radial 0.95 1.0 0.8 'F472B6' 0x55), $null, $tile)
    $dc.Pop()
    # Borde fino para que la baldosa se distinga sobre barras de tareas oscuras
    $dc.DrawRoundedRectangle($null, (New-Object System.Windows.Media.Pen (B '#3334D399'), 4), (New-Object System.Windows.Rect 10, 10, 236, 236), 54, 54)
    $dc.DrawGeometry($textFill, $null, $glyph)
    $dc.Pop(); $dc.Close()
    $rtb = New-Object System.Windows.Media.Imaging.RenderTargetBitmap $size, $size, 96, 96, ([System.Windows.Media.PixelFormats]::Pbgra32)
    $rtb.Render($dv)
    $enc = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $enc.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($rtb))
    $ms = New-Object System.IO.MemoryStream
    $enc.Save($ms)
    return , $ms.ToArray()
}

if ($Preview) {
    # Vista previa: el icono a 256 px y a tamaños pequeños, uno al lado del otro
    [System.IO.File]::WriteAllBytes($Preview, (New-IconPng 256))
    foreach ($sz in 48, 32, 16) { [System.IO.File]::WriteAllBytes(($Preview -replace '\.png$', "-$sz.png"), (New-IconPng $sz)) }
    return
}

$sizes = 256, 64, 48, 32, 24, 16
$pngs = @()
foreach ($sz in $sizes) { $pngs += , (New-IconPng $sz) }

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
Write-Host "Icono generado en $assets"
