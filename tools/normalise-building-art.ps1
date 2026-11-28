<#
.SYNOPSIS
  Snaps generated building art onto its block-out template so the footprint is exactly widthTiles wide.

.DESCRIPTION
  The image model follows the template closely but not perfectly: a facade can come back a few percent narrower,
  or a few pixels off-centre or off the base line. This measures the generated facade (median left/right edge over
  the lower facade, and the base row) and stretches/shifts the image horizontally and vertically so those edges
  land exactly on the template's. The output keeps the template's canvas, so the city generator can place every
  building at templatePixelsPerTile with its pivot on the template base line.

.EXAMPLE
  ./tools/normalise-building-art.ps1 -Template tools/templates/bakery.png -Image raw/bakery.png -Out Assets/.../bakery.png
#>
param(
    [Parameter(Mandatory)] [string]$Template,
    [Parameter(Mandatory)] [string]$Image,
    [Parameter(Mandatory)] [string]$Out
)
Add-Type -AssemblyName System.Drawing

function Read-Alpha([string]$path) {
    $bmp = [System.Drawing.Bitmap]::FromFile((Resolve-Path $path))
    $w = $bmp.Width; $h = $bmp.Height
    $data = $bmp.LockBits((New-Object System.Drawing.Rectangle 0, 0, $w, $h), 'ReadOnly', [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $bytes = New-Object byte[] ($data.Stride * $h)
    [Runtime.InteropServices.Marshal]::Copy($data.Scan0, $bytes, 0, $bytes.Length)
    $stride = $data.Stride
    $bmp.UnlockBits($data); $bmp.Dispose()
    # Per-row leftmost/rightmost opaque pixel.
    $L = New-Object int[] $h; $R = New-Object int[] $h
    for ($y = 0; $y -lt $h; $y++) {
        $L[$y] = -1; $R[$y] = -1; $row = $y * $stride
        for ($x = 0; $x -lt $w; $x++) { if ($bytes[$row + $x * 4 + 3] -ge 128) { $L[$y] = $x; break } }
        for ($x = $w - 1; $x -ge 0; $x--) { if ($bytes[$row + $x * 4 + 3] -ge 128) { $R[$y] = $x; break } }
    }
    [pscustomobject]@{ W = $w; H = $h; L = $L; R = $R }
}

function Median([double[]]$v) { $s = $v | Sort-Object; $s[[int]($s.Count / 2)] }

# Facade measurement: base row = lowest row at least half the expected width; edges = median over the lower facade.
function Measure-Facade($m, [double]$expectWidth, [int]$facadeRows) {
    $base = $m.H - 1
    while ($base -gt 0 -and ($m.L[$base] -lt 0 -or ($m.R[$base] - $m.L[$base]) -lt $expectWidth * 0.5)) { $base-- }
    $ls = @(); $rs = @()
    for ($y = $base - [int]($facadeRows * 0.6); $y -le $base - [int]($facadeRows * 0.08); $y++) {
        if ($m.L[$y] -ge 0) { $ls += $m.L[$y]; $rs += $m.R[$y] }
    }
    [pscustomobject]@{ Base = $base; Left = (Median $ls); Right = (Median $rs) }
}

$t = Read-Alpha $Template
$tBase = $t.H - 1; while ($t.L[$tBase] -lt 0) { $tBase-- }
$tTop = 0; while ($t.L[$tTop] -lt 0) { $tTop++ }
$tWidth = $t.R[$tBase] - $t.L[$tBase]
$tm = Measure-Facade $t $tWidth ($tBase - $tTop)

$m = Read-Alpha $Image
$mm = Measure-Facade $m $tWidth ($tBase - $tTop)

# Map image x so mm.Left->tm.Left, mm.Right->tm.Right; image y so the base lines match (vertical scale 1).
$sx = ($tm.Right - $tm.Left) / [double]($mm.Right - $mm.Left)
$dx = $tm.Left - $mm.Left * $sx
$dy = $tm.Base - $mm.Base

$src = [System.Drawing.Bitmap]::FromFile((Resolve-Path $Image))
$dst = New-Object System.Drawing.Bitmap $t.W, $t.H, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($dst)
$g.Clear([System.Drawing.Color]::Transparent)
$g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'
$attr = New-Object System.Drawing.Imaging.ImageAttributes; $attr.SetWrapMode('TileFlipXY')
$destRect = New-Object System.Drawing.Rectangle ([int][Math]::Round($dx)), $dy, ([int][Math]::Round($m.W * $sx)), $m.H
$g.DrawImage($src, $destRect, 0, 0, $m.W, $m.H, [System.Drawing.GraphicsUnit]::Pixel, $attr)
$g.Dispose(); $src.Dispose()
$dir = Split-Path -Parent $Out
if ($dir) { New-Item -ItemType Directory -Force $dir | Out-Null }
$dst.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png); $dst.Dispose()

[pscustomobject]@{
    Image = Split-Path -Leaf $Image
    WidthBefore = $mm.Right - $mm.Left; WidthTemplate = $tm.Right - $tm.Left
    ScaleX = [Math]::Round($sx, 3); ShiftX = [Math]::Round($dx, 1); ShiftY = $dy
}
