$ErrorActionPreference = 'Stop'
# Draws the program icon: a pixel-art PC-G850 on a red rounded square, on a 128 x 128
# grid, and writes src\desktop\app.ico (16-256 px, PNG inside) and icon_img.png (1024 px).
# アイコンを描く：赤い角丸の四角に、ドット絵の PC-G850（128×128 の升目）。app.ico と icon_img.png を書く。
Add-Type -AssemblyName System.Drawing
$asm=[System.Drawing.Image].Assembly
$pngFormat=$asm.GetType('System.Drawing.Imaging.ImageFormat')::Png
$root = Split-Path $PSScriptRoot -Parent
$N = 128
$bmp = New-Object System.Drawing.Bitmap $N, $N, 'Format32bppArgb'
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.Clear(([System.Drawing.Color]::FromArgb(0,0,0,0)))

function C([int]$r, [int]$gr, [int]$b) { [System.Drawing.Color]::FromArgb(255, $r, $gr, $b) }
function Box([int]$x, [int]$y, [int]$w, [int]$h, $color) {
    if ($w -le 0 -or $h -le 0) { return }
    $brush = New-Object System.Drawing.SolidBrush $color
    $g.FillRectangle($brush, $x, $y, $w, $h); $brush.Dispose()
}
# How far a row is set in at a rounded corner of radius r (a staircase, as pixel art draws it).
function Inset([int]$row, [int]$h, [int]$r) {
    $d = [Math]::Min($row, $h - 1 - $row)
    if ($d -ge $r) { return 0 }
    $dy = $r - $d - 0.5
    return [int]($r - [Math]::Floor([Math]::Sqrt([Math]::Max(0, $r * $r - $dy * $dy))))
}
# A rounded rectangle; with $bottom, each row's colour runs from $color at the top to $bottom.
function Round([int]$x, [int]$y, [int]$w, [int]$h, [int]$r, $color, $bottom = $null) {
    for ($row = 0; $row -lt $h; $row++) {
        $c = $color
        if ($bottom) {
            $t = $row / [Math]::Max(1, $h - 1)
            $c = C ([int]($color.R + ($bottom.R - $color.R) * $t)) ([int]($color.G + ($bottom.G - $color.G) * $t)) ([int]($color.B + ($bottom.B - $color.B) * $t))
        }
        $in = Inset $row $h $r
        Box ($x + $in) ($y + $row) ($w - 2 * $in) 1 $c
    }
}
# A key: its face, a lighter top edge and a darker bottom edge.
function Key([int]$x, [int]$y, [int]$w, [int]$h, $face) {
    Box $x ($y + 1) $w $h (C 14 16 26)
    Box $x $y $w $h $face
    Box $x $y $w 1 (C ([Math]::Min(255, $face.R + 45)) ([Math]::Min(255, $face.G + 45)) ([Math]::Min(255, $face.B + 45)))
}
# A 3 x 5 pixel font for the lettering.
$font = @{
    'S' = '111100111001111'; 'H' = '101101111101101'; 'A' = '010101111101101'; 'R' = '110101110101101'; 'P' = '110101110100100'
    'G' = '011100101101011'; '8' = '111101111101111'; '5' = '111100111001111'; '0' = '111101101101111'; 'C' = '011100100100011'; '-' = '000000111000000'
    'U' = '101101101101111'; 'N' = '110101101101101'; 'M' = '101111101101101'; 'O' = '111101101101111'; 'D' = '110101101101110'; 'E' = '111100110100111'; ' ' = '000000000000000'
}
function Text([string]$s, [int]$x, [int]$y, $color) {
    foreach ($ch in $s.ToCharArray()) {
        $bits = $font[[string]$ch]
        for ($i = 0; $i -lt 15; $i++) { if ($bits[$i] -eq '1') { Box ($x + $i % 3) ($y + [Math]::Floor($i / 3)) 1 1 $color } }
        $x += 4
    }
}

# The red tile: a dark rim, a red face lighter at the top, and a highlight along the top.
Round 4 4 120 120 18 (C 104 8 16)
Round 6 6 116 116 16 (C 238 62 58) (C 176 20 28)
Round 10 8 108 3 2 (C 255 128 116)
# The machine's shadow, then the case.
Round 14 31 104 74 6 (C 112 12 20)
Round 11 27 106 74 6 (C 12 15 28)
Round 12 28 104 72 5 (C 62 74 112) (C 38 46 74)
Box 16 29 96 1 (C 92 106 150)
# The dark panel round the glass, with SHARP and the model name.
Round 15 31 62 34 3 (C 24 28 44)
Text 'SHARP' 19 34 (C 240 242 248)
Text 'G850' 59 34 (C 200 206 220)
# The glass, a little text on it, and its highlight.
Box 18 41 56 21 (C 120 140 96)
Box 19 42 54 19 (C 168 188 140)
Box 19 42 54 1 (C 196 212 170)
$ink = C 40 52 36
Text 'RUN MODE' 22 45 $ink
Box 22 52 1 1 $ink; Box 23 53 1 1 $ink; Box 22 54 1 1 $ink
Box 26 52 1 3 $ink
# The keys right of the glass: 6 x 4, BASIC and TEXT teal, 2ndF orange, CLS red.
$grey = C 92 98 116; $teal = C 64 172 164; $orange = C 246 156 54; $red = C 228 70 60
for ($r = 0; $r -lt 4; $r++) {
    for ($c = 0; $c -lt 6; $c++) {
        $face = $grey
        if ($r -eq 0 -and $c -lt 2) { $face = $teal }
        if ($r -eq 1 -and $c -eq 0) { $face = $orange }
        if ($r -eq 1 -and $c -eq 5) { $face = $red }
        Key (80 + $c * 6) (32 + $r * 8) 5 5 $face
    }
}
# The number keys: 5 x 4, larger and darker, the last column R.CM, M+ and a tall return.
$dark = C 58 60 70
for ($r = 0; $r -lt 4; $r++) {
    for ($c = 0; $c -lt 5; $c++) {
        if ($c -eq 4 -and $r -ge 2) { continue }
        Key (80 + $c * 7) (68 + $r * 8) 6 6 $(if ($c -eq 4) { $grey } else { $dark })
    }
}
Key 108 84 6 14 $grey
# The letter keys: four rows under the glass.
$pale = C 112 122 146; $light = C 176 182 198
Key 16 68 6 4 $pale
for ($i = 0; $i -lt 10; $i++) { Key (23 + $i * 5) 68 4 4 $grey }
Key 73 68 4 4 $grey
Key 16 75 8 4 $pale
for ($i = 0; $i -lt 10; $i++) { Key (25 + $i * 5) 75 4 4 $grey }
Key 75 75 3 11 $grey
Key 16 82 10 4 $orange
for ($i = 0; $i -lt 8; $i++) { Key (27 + $i * 5) 82 4 4 $grey }
Key 68 82 4 4 $light
Key 22 89 5 4 $grey
Box 29 90 23 2 (C 22 24 34)
Key 55 89 4 4 $grey
Key 63 89 4 4 $light; Key 68 89 4 4 $light; Key 73 89 4 4 $light
$g.Dispose()

# Sizes: 256 and 128 are the grid doubled and as drawn; the smaller ones are scaled down smoothly.
function Scaled([int]$size) {
    $out = New-Object System.Drawing.Bitmap $size, $size, 'Format32bppArgb'
    $s = [System.Drawing.Graphics]::FromImage($out)
    if ($size % $N -eq 0) { $s.InterpolationMode = 'NearestNeighbor'; $s.PixelOffsetMode = 'Half' }
    else { $s.InterpolationMode = 'HighQualityBicubic'; $s.PixelOffsetMode = 'HighQuality' }
    $s.DrawImage($bmp, 0, 0, $size, $size); $s.Dispose()
    return $out
}
$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs = foreach ($size in $sizes) {
    $b = Scaled $size; $ms = New-Object System.IO.MemoryStream
    $b.Save($ms, $pngFormat); $b.Dispose()
    , $ms.ToArray()
}
# The ICO: a header, one directory entry per size, then the PNGs.
$ico = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $ico
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $d = $sizes[$i] % 256
    $w.Write([byte]$d); $w.Write([byte]$d); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $root 'src\desktop\app.ico'), $ico.ToArray())
$big = Scaled 1024; $big.Save((Join-Path $root 'icon_img.png'), $pngFormat); $big.Dispose()
$bmp.Dispose()
Write-Host 'Wrote src\desktop\app.ico and icon_img.png'
