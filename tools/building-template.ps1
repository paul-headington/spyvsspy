<#
.SYNOPSIS
  Draws a grey block-out template of a building in the game's projection, for template-guided art generation.

.DESCRIPTION
  The game uses a parallel (oblique) top-down projection: every building is a flat front facade (vertical edges
  perfectly vertical) with a flat roof rectangle directly above it. No perspective, no vanishing point.

  The template is what an image model paints over, so generated buildings match the grid exactly:
    - facade: light grey, with a faint line at each storey
    - roof: darker grey rectangle above the facade, with a pale parapet rim
    - door: a dark box where the door must go
    - thick near-black outline, transparent background

  Sizes are in tiles (1 tile = -PixelsPerTile px). Storeys are 3 tiles; a shop ground floor is 3.6.

.EXAMPLE
  ./tools/building-template.ps1 -Name bakery -WidthTiles 5 -Storeys 2 -ShopGroundFloor -DoorTiles 3.2 -Out templates/bakery.png
#>
param(
    [string]$Name = "building",
    [double]$WidthTiles = 5,
    [int]$Storeys = 2,
    [switch]$ShopGroundFloor,
    [double]$RoofDepthTiles = 2.5,
    [double]$DoorTiles = -1,          # door centre, tiles from the left edge; -1 = centred
    [double]$DoorWidthTiles = 1.2,
    [int]$PixelsPerTile = 96,
    [string]$Out = "template.png"
)

Add-Type -AssemblyName System.Drawing

$ground = if ($ShopGroundFloor) { 3.6 } else { 3.0 }
$facadeTiles = $ground + 3.0 * ($Storeys - 1)
$P = $PixelsPerTile
$outline = [int][Math]::Max(4, $P / 16)
$margin = 16

$bw = [int]($WidthTiles * $P); $fh = [int]($facadeTiles * $P); $rh = [int]($RoofDepthTiles * $P)
# Canvas sides rounded up to multiples of 16 (image models want that), building anchored bottom-centre.
$cw = [int]([Math]::Ceiling(($bw + 2 * $margin) / 16.0) * 16)
$ch = [int]([Math]::Ceiling(($fh + $rh + 2 * $margin) / 16.0) * 16)
$x0 = [int](($cw - $bw) / 2); $yBase = $ch - $margin; $yFacadeTop = $yBase - $fh; $yRoofTop = $yFacadeTop - $rh

$bmp = New-Object System.Drawing.Bitmap $cw, $ch, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.Clear([System.Drawing.Color]::Transparent)
$g.SmoothingMode = 'None'

function Brush($hex) { New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml($hex)) }
$line = [System.Drawing.ColorTranslator]::FromHtml('#1E1C21')

# Roof: dark surface with a pale parapet rim.
$g.FillRectangle((Brush '#D9D2C3'), $x0, $yRoofTop, $bw, $rh)
$rim = [int]($P * 0.25)
$g.FillRectangle((Brush '#5C5B63'), $x0 + $rim, $yRoofTop + $rim, $bw - 2 * $rim, $rh - $rim)

# Facade with faint storey lines.
$g.FillRectangle((Brush '#C9C9C9'), $x0, $yFacadeTop, $bw, $fh)
$storeyPen = New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml('#A9A9A9')), ([Math]::Max(2, $P / 32))
$y = $yBase - [int]($ground * $P)
for ($s = 1; $s -lt $Storeys; $s++) { $g.DrawLine($storeyPen, $x0, $y, $x0 + $bw, $y); $y -= [int](3.0 * $P) }

# Door box (omitted when -DoorWidthTiles is 0, e.g. rear buildings).
if ($DoorWidthTiles -gt 0) {
    $doorCentre = if ($DoorTiles -lt 0) { $WidthTiles / 2 } else { $DoorTiles }
    $dw = [int]($DoorWidthTiles * $P); $dh = [int](2.2 * $P)
    $dx = [int]($x0 + $doorCentre * $P - $dw / 2)
    $g.FillRectangle((Brush '#3A3A40'), $dx, $yBase - $dh, $dw, $dh)
}

# Outlines: silhouette, roof/facade edge, roof inner rim.
$pen = New-Object System.Drawing.Pen $line, $outline
$pen.Alignment = 'Inset'
$g.DrawRectangle($pen, $x0, $yRoofTop, $bw, $fh + $rh)
$g.DrawLine($pen, $x0, $yFacadeTop, $x0 + $bw, $yFacadeTop)
$thin = New-Object System.Drawing.Pen $line, ([Math]::Max(2, $outline / 2))
$g.DrawRectangle($thin, $x0 + $rim, $yRoofTop + $rim, $bw - 2 * $rim, $rh - $rim)

$dir = Split-Path -Parent $Out
if ($dir) { New-Item -ItemType Directory -Force $dir | Out-Null }
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()

[pscustomobject]@{
    Name = $Name; Canvas = "${cw}x${ch}"; Building = "${bw}x$($fh + $rh)"
    BuildingLeft = $x0; BuildingTop = $yRoofTop; BuildingBottom = $yBase; FacadeTop = $yFacadeTop
    PixelsPerTile = $P; Out = $Out
}
