# Draws assets\suzul.ico (16 to 256 px) and assets\suzul.svg. Uses only what is part of Windows.
#   powershell -NoProfile -Sta -ExecutionPolicy Bypass -File scripts\make-icon.ps1
param([string]$Out = (Join-Path (Split-Path $PSScriptRoot) 'assets'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase
New-Item -ItemType Directory -Force $Out | Out-Null
# The line of air and the glider on it, on a 256 x 256 field. SuzulMark in src\UI\GlideLine.cs uses the same numbers.
$line = 'M 22,142 C 54,194 106,198 144,150 C 172,114 202,92 236,98 C 205,107 184,131 160,164 C 116,226 48,214 22,142 Z'
# Small sizes: the same idea, bolder, so that it is still a line at 16 px.
$bold = 'M 14,138 C 50,186 100,188 138,140 C 168,102 202,78 244,88 C 212,100 192,132 166,168 C 118,234 38,224 14,138 Z'
$tile = '#0E4644'; $air = '#F2F8F5'; $sun = '#FFB637'
function New-Brush([string]$c) { $b = New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString($c)); $b.Freeze(); $b }
function Get-Picture([int]$size) {
  $small = $size -le 32; $k = $size / 256.0
  $v = New-Object Windows.Media.DrawingVisual; $d = $v.RenderOpen()
  $d.PushTransform((New-Object Windows.Media.ScaleTransform $k, $k))
  if ($small) { $d.DrawRoundedRectangle((New-Brush $tile), $null, (New-Object Windows.Rect 0, 0, 256, 256), 56, 56) }
  else { $d.DrawRoundedRectangle((New-Brush $tile), $null, (New-Object Windows.Rect 4, 4, 248, 248), 58, 58) }
  $d.DrawGeometry((New-Brush $air), $null, [Windows.Media.Geometry]::Parse($(if ($small) { $bold } else { $line })))
  $r = $(if ($small) { 32 } else { 23 }); $c = $(if ($small) { New-Object Windows.Point 104, 86 } else { New-Object Windows.Point 108, 104 })
  $d.DrawEllipse((New-Brush $sun), $null, $c, $r, $r); $d.Pop(); $d.Close()
  $b = New-Object Windows.Media.Imaging.RenderTargetBitmap $size, $size, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32); $b.Render($v)
  New-Object Windows.Media.Imaging.FormatConvertedBitmap $b, ([Windows.Media.PixelFormats]::Bgra32), $null, 0
}
function Get-Png($b) { $e = New-Object Windows.Media.Imaging.PngBitmapEncoder; $e.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($b)); $m = New-Object IO.MemoryStream; $e.Save($m); , $m.ToArray() }
function Get-Dib($b, [int]$n) {
  # 32-bit picture, bottom row first, followed by an empty mask: readable by every Windows program.
  $stride = 4 * $n; $px = New-Object byte[] ($stride * $n); $b.CopyPixels($px, $stride, 0)
  $m = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $m
  $w.Write([int]40); $w.Write([int]$n); $w.Write([int](2 * $n)); $w.Write([int16]1); $w.Write([int16]32); 1..6 | ForEach-Object { $w.Write([int]0) }
  for ($y = $n - 1; $y -ge 0; $y--) { $w.Write($px, $y * $stride, $stride) }
  $w.Write((New-Object byte[] ([int][Math]::Ceiling($n / 32.0) * 4 * $n))); $w.Flush(); , $m.ToArray()
}
$sizes = 16, 20, 24, 32, 40, 48, 64, 96, 128, 256
$data = @(foreach ($s in $sizes) { $p = Get-Picture $s; if ($s -eq 256) { , (Get-Png $p) } else { , (Get-Dib $p $s) } })
$f = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $f
$w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$sizes.Count); $at = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
  $n = [byte]($sizes[$i] % 256); $w.Write($n); $w.Write($n); $w.Write([byte]0); $w.Write([byte]0); $w.Write([int16]1); $w.Write([int16]32); $w.Write([int]$data[$i].Length); $w.Write([int]$at); $at += $data[$i].Length
}
foreach ($x in $data) { $w.Write([byte[]]$x) }
$w.Flush(); [IO.File]::WriteAllBytes((Join-Path $Out 'suzul.ico'), $f.ToArray())
$svg = @"
<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256" role="img" aria-label="Süzül">
  <rect x="4" y="4" width="248" height="248" rx="58" fill="$tile"/>
  <path d="$line" fill="$air"/>
  <circle cx="108" cy="104" r="23" fill="$sun"/>
</svg>
"@
[IO.File]::WriteAllText((Join-Path $Out 'suzul.svg'), $svg.Replace("`r`n", "`n") + "`n", (New-Object Text.UTF8Encoding $false))
"Written: $Out\suzul.ico ($($sizes -join ', ') px), $Out\suzul.svg"
