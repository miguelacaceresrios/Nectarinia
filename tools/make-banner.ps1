# Genera el banner del README: fondo oscuro con brillos esmeralda y rosa y el titulo con degradado.
# Salida: docs\banner.png

Add-Type -AssemblyName PresentationCore, WindowsBase, PresentationFramework
$ErrorActionPreference = 'Stop'
function C([string]$h) { [System.Windows.Media.ColorConverter]::ConvertFromString($h) }
function B([string]$h) { New-Object System.Windows.Media.SolidColorBrush (C $h) }
function Radial($cx, $cy, $rx, $ry, $col) {
  $g = New-Object System.Windows.Media.RadialGradientBrush
  $g.Center = New-Object System.Windows.Point $cx, $cy
  $g.GradientOrigin = $g.Center
  $g.RadiusX = $rx; $g.RadiusY = $ry
  # Caida suave (tipo ease-out) para que el brillo no deje bordes
  $a = [Convert]::ToInt32($col.Substring(1,2),16); $rgb = $col.Substring(3)
  foreach ($st in @(@(0,1.0),@(0.25,0.62),@(0.5,0.3),@(0.75,0.1),@(1,0))) {
    $al = [int]($a * $st[1]); $hex = '#' + $al.ToString('X2') + $rgb
    $g.GradientStops.Add((New-Object System.Windows.Media.GradientStop (C $hex), $st[0]))
  }
  $g
}
$Out = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\docs\banner.png'))
$W = 1280; $H = 320; $scale = 1.5
$dv = New-Object System.Windows.Media.DrawingVisual
$dc = $dv.RenderOpen()
$dc.PushTransform((New-Object System.Windows.Media.ScaleTransform $scale, $scale))
$rect = New-Object System.Windows.Rect 0, 0, $W, $H
$clip = New-Object System.Windows.Media.RectangleGeometry $rect, 28, 28
$dc.PushClip($clip)
$dc.DrawRectangle((B '#0A0F0D'), $null, $rect)
$dc.DrawRectangle((Radial 0.12 0.0 0.85 1.9 '#4810B981'), $null, $rect)
$dc.DrawRectangle((Radial 0.92 1.0 0.75 1.7 '#3AF472B6'), $null, $rect)

$face = New-Object System.Windows.Media.FontFamily 'Segoe UI Variable Display'
$tf = New-Object System.Windows.Media.Typeface $face, ([System.Windows.FontStyles]::Normal), ([System.Windows.FontWeights]::SemiBold), ([System.Windows.FontStretches]::Normal)
$fill = New-Object System.Windows.Media.LinearGradientBrush
$fill.StartPoint = '0,0'; $fill.EndPoint = '1,0'
$fill.GradientStops.Add((New-Object System.Windows.Media.GradientStop (C '#A7F3D0'), 0))
$fill.GradientStops.Add((New-Object System.Windows.Media.GradientStop (C '#FFFFFF'), 0.5))
$fill.GradientStops.Add((New-Object System.Windows.Media.GradientStop (C '#FBCFE8'), 1))
$ft = New-Object System.Windows.Media.FormattedText 'Nectarinia', ([Globalization.CultureInfo]::InvariantCulture), ([System.Windows.FlowDirection]::LeftToRight), $tf, 112, $fill, 1.0
$x = ($W - $ft.Width) / 2; $y = ($H - $ft.Height) / 2 - 4
$dc.DrawText($ft, (New-Object System.Windows.Point $x, $y))
# Borde fino
$pen = New-Object System.Windows.Media.Pen (B '#1F2A27'), 1
$dc.DrawRoundedRectangle($null, $pen, (New-Object System.Windows.Rect 0.5, 0.5, ($W-1), ($H-1)), 28, 28)
$dc.Pop(); $dc.Pop(); $dc.Close()
$rtb = New-Object System.Windows.Media.Imaging.RenderTargetBitmap ([int]($W*$scale)), ([int]($H*$scale)), 96, 96, ([System.Windows.Media.PixelFormats]::Pbgra32)
$rtb.Render($dv)
# Tramado ordenado (Bayer 4x4) de 1 nivel: evita bandas en los degradados oscuros
# y, al ser un patron regular, el PNG se comprime mucho mejor que con ruido aleatorio.
Add-Type -TypeDefinition @'
public static class Dither {
  public static void Apply(byte[] px, int width) {
    int[] m = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
    for (int i = 0; i < px.Length; i += 4) {
      if (px[i + 3] == 0) continue;
      int p = i / 4, x = p % width, y = p / width;
      int n = m[(y & 3) * 4 + (x & 3)] < 8 ? 0 : 1;
      for (int c = 0; c < 3; c++) { int v = px[i + c] + n; px[i + c] = (byte)(v > px[i + 3] ? px[i + 3] : v); }
    }
  }
}
'@
$stride = $rtb.PixelWidth * 4
$px = New-Object byte[] ($stride * $rtb.PixelHeight)
$rtb.CopyPixels($px, $stride, 0)
[Dither]::Apply($px, $rtb.PixelWidth)
$wb = [System.Windows.Media.Imaging.BitmapSource]::Create($rtb.PixelWidth, $rtb.PixelHeight, 96, 96, [System.Windows.Media.PixelFormats]::Pbgra32, $null, $px, $stride)
$enc = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
$enc.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($wb))
$fs = [System.IO.File]::Create($Out); $enc.Save($fs); $fs.Close()
Write-Host "Banner generado en $Out"
