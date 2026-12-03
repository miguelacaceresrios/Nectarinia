# Genera el logo de Nectarinia (gota de nectar sobre degradado malaquita -> violeta, gota amarilla (suimanga))
# Salida: src\Nectarinia\Assets\nectarinia.ico (16-256 px) y logo-64.png
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'
$assets = Join-Path $PSScriptRoot '..\src\Nectarinia\Assets'
New-Item -ItemType Directory -Force $assets | Out-Null

function New-Logo([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.InterpolationMode = 'HighQualityBicubic'
    $g.Clear([System.Drawing.Color]::Transparent)
    $s = $size / 256.0
    $g.ScaleTransform($s, $s)

    # Cuadrado redondeado con degradado
    $r = 56; $rect = New-Object System.Drawing.RectangleF 8, 8, 240, 240
    $bg = New-Object System.Drawing.Drawing2D.GraphicsPath
    $bg.AddArc($rect.X, $rect.Y, $r, $r, 180, 90)
    $bg.AddArc($rect.Right - $r, $rect.Y, $r, $r, 270, 90)
    $bg.AddArc($rect.Right - $r, $rect.Bottom - $r, $r, $r, 0, 90)
    $bg.AddArc($rect.X, $rect.Bottom - $r, $r, $r, 90, 90)
    $bg.CloseFigure()
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(255, 14, 159, 110)), ([System.Drawing.Color]::FromArgb(255, 109, 40, 217)), 45.0
    $g.FillPath($grad, $bg)

    # Brillo superior sutil
    $shine = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.RectangleF 8, 8, 240, 130), ([System.Drawing.Color]::FromArgb(60, 255, 255, 255)), ([System.Drawing.Color]::FromArgb(0, 255, 255, 255)), 90.0
    $g.FillPath($shine, $bg)

    # Gota de nectar
    $drop = New-Object System.Drawing.Drawing2D.GraphicsPath
    $drop.AddBezier(128, 46, 150, 84, 188, 112, 188, 150)
    $drop.AddArc(68, 90, 120, 120, 0, 180)
    $drop.AddBezier(68, 150, 68, 112, 106, 84, 128, 46)
    $drop.CloseFigure()
    $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 250, 204, 21))), $drop)

    # Reflejo dentro de la gota
    $hl = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(140, 255, 255, 255))
    $g.FillEllipse($hl, 92, 128, 26, 40)

    $g.Dispose()
    return $bmp
}

$sizes = 256, 64, 48, 32, 24, 16
$pngs = @()
foreach ($sz in $sizes) {
    $bmp = New-Logo $sz
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    if ($sz -eq 64) { $bmp.Save((Join-Path $assets 'logo-64.png'), [System.Drawing.Imaging.ImageFormat]::Png) }
    $bmp.Dispose()
    $pngs += , $ms.ToArray()
}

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
Write-Host "Iconos generados en $assets"
