<#
.SYNOPSIS
  Measures how faithfully generated building art follows its block-out template.

.DESCRIPTION
  For each image, compares its opaque silhouette (alpha >= 128) with the template's:
    - IoU: overlap of the two silhouettes (1.0 = identical)
    - Left/right edge drift: for every row of the facade, how far the image's outermost opaque pixel sits from the
      template's edge (max and mean, in pixels). Perspective art splays, so drift grows towards the top.
    - Taper: right-edge minus left-edge width at the top of the facade vs at the bottom (0 = parallel sides)
  Also writes a comparison sheet with the template outline overlaid in red.
#>
param(
    [Parameter(Mandatory)] [string]$Template,
    [Parameter(Mandatory)] [string[]]$Images,
    [string]$Sheet = "comparison.png"
)
Add-Type -AssemblyName System.Drawing

function Read-Alpha([string]$path) {
    $bmp = [System.Drawing.Bitmap]::FromFile($path)
    $w = $bmp.Width; $h = $bmp.Height
    $rect = New-Object System.Drawing.Rectangle 0, 0, $w, $h
    $data = $bmp.LockBits($rect, 'ReadOnly', [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $bytes = New-Object byte[] ($data.Stride * $h)
    [Runtime.InteropServices.Marshal]::Copy($data.Scan0, $bytes, 0, $bytes.Length)
    $bmp.UnlockBits($data); $bmp.Dispose()
    $a = New-Object bool[] ($w * $h)
    for ($y = 0; $y -lt $h; $y++) { for ($x = 0; $x -lt $w; $x++) { $a[$y * $w + $x] = $bytes[$y * $data.Stride + $x * 4 + 3] -ge 128 } }
    [pscustomobject]@{ W = $w; H = $h; A = $a }
}

function Row-Extent($m, [int]$y) {
    $l = -1; $r = -1
    for ($x = 0; $x -lt $m.W; $x++) { if ($m.A[$y * $m.W + $x]) { if ($l -lt 0) { $l = $x }; $r = $x } }
    ,@($l, $r)
}

$t = Read-Alpha $Template
# Facade rows of the template: rows whose extent equals the full building width, below the roof.
$tTop = 0; while ($tTop -lt $t.H -and (Row-Extent $t $tTop)[0] -lt 0) { $tTop++ }
$tBottom = $t.H - 1; while ($tBottom -gt 0 -and (Row-Extent $t $tBottom)[0] -lt 0) { $tBottom-- }
$tExt = Row-Extent $t ([int](($tTop + $tBottom) / 2))

$results = foreach ($img in $Images) {
    $m = Read-Alpha $img
    if ($m.W -ne $t.W -or $m.H -ne $t.H) { Write-Warning "$img is $($m.W)x$($m.H), template $($t.W)x$($t.H)"; continue }
    $inter = 0; $union = 0
    for ($i = 0; $i -lt $t.A.Length; $i++) { if ($t.A[$i] -and $m.A[$i]) { $inter++ }; if ($t.A[$i] -or $m.A[$i]) { $union++ } }

    $maxL = 0; $maxR = 0; $sumL = 0; $sumR = 0; $n = 0
    $span = $tBottom - $tTop
    $lo = $tTop + [int]($span * 0.05); $hi = $tBottom - [int]($span * 0.05)
    for ($y = $lo; $y -le $hi; $y += 2) {
        $e = Row-Extent $m $y
        if ($e[0] -lt 0) { continue }
        $dl = [Math]::Abs($e[0] - $tExt[0]); $dr = [Math]::Abs($e[1] - $tExt[1])
        $maxL = [Math]::Max($maxL, $dl); $maxR = [Math]::Max($maxR, $dr); $sumL += $dl; $sumR += $dr; $n++
    }
    $eTop = Row-Extent $m $lo; $eBot = Row-Extent $m $hi
    [pscustomobject]@{
        Image = Split-Path -Leaf $img
        IoU = [Math]::Round($inter / [double]$union, 3)
        LeftDriftMax = $maxL; LeftDriftMean = [Math]::Round($sumL / [Math]::Max(1, $n), 1)
        RightDriftMax = $maxR; RightDriftMean = [Math]::Round($sumR / [Math]::Max(1, $n), 1)
        TaperPx = ($eTop[1] - $eTop[0]) - ($eBot[1] - $eBot[0])
    }
}
$results | Format-Table -AutoSize | Out-String

# Comparison sheet: template, then each image with the template outline in red.
$all = @($Template) + $Images
$sheetBmp = New-Object System.Drawing.Bitmap ($t.W * $all.Count + 10 * ($all.Count + 1)), ($t.H + 50)
$g = [System.Drawing.Graphics]::FromImage($sheetBmp)
$g.Clear([System.Drawing.Color]::FromArgb(158, 161, 168))
$font = New-Object System.Drawing.Font("Segoe UI", 12, [System.Drawing.FontStyle]::Bold)
$red = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(220, 230, 40, 40)), 2
for ($k = 0; $k -lt $all.Count; $k++) {
    $ox = 10 + $k * ($t.W + 10)
    $img = [System.Drawing.Image]::FromFile($all[$k]); $g.DrawImage($img, $ox, 10, $t.W, $t.H); $img.Dispose()
    if ($k -gt 0) { $g.DrawRectangle($red, $ox + $tExt[0], 10 + $tTop, $tExt[1] - $tExt[0], $tBottom - $tTop) }
    $g.DrawString([IO.Path]::GetFileNameWithoutExtension($all[$k]), $font, [System.Drawing.Brushes]::Black, [float]$ox, [float]($t.H + 18))
}
$sheetBmp.Save($Sheet, [System.Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $sheetBmp.Dispose()
