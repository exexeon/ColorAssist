# Generates ColorAssist.ico (16..128 px as 32-bit DIB, 256 px as PNG)
Add-Type -AssemblyName System.Drawing
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$pngs = @()

function RoundRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

foreach ($s in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $g.Clear([System.Drawing.Color]::Transparent)

    $k = $s / 256.0
    # background: rounded square with deep indigo gradient
    $bg = RoundRect (4*$k) (4*$k) (248*$k) (248*$k) (56*$k)
    $rect = New-Object System.Drawing.RectangleF 0, 0, $s, $s
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(255, 44, 36, 92)), ([System.Drawing.Color]::FromArgb(255, 18, 20, 48)), 45.0
    $g.FillPath($grad, $bg)

    # lens: circle split pink (left) / blue (right), each with its own gradient
    $cx = 128*$k; $cy = 128*$k; $r = 86*$k
    $lens = New-Object System.Drawing.RectangleF ($cx-$r), ($cy-$r), (2*$r), (2*$r)
    $pink = New-Object System.Drawing.Drawing2D.LinearGradientBrush $lens, ([System.Drawing.Color]::FromArgb(255, 255, 120, 190)), ([System.Drawing.Color]::FromArgb(255, 230, 30, 130)), 90.0
    $blue = New-Object System.Drawing.Drawing2D.LinearGradientBrush $lens, ([System.Drawing.Color]::FromArgb(255, 90, 200, 255)), ([System.Drawing.Color]::FromArgb(255, 40, 100, 240)), 90.0
    $g.FillPie($pink, $lens.X, $lens.Y, $lens.Width, $lens.Height, 90, 180)
    $g.FillPie($blue, $lens.X, $lens.Y, $lens.Width, $lens.Height, 270, 180)

    # arrow-ish swap hint: small curved arc from pink side into blue side (skip at tiny sizes)
    if ($s -ge 32) {
        $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(230, 255, 255, 255)), ([float](10*$k))
        $pen.StartCap = 'Round'; $pen.EndCap = 'ArrowAnchor'
        $g.DrawArc($pen, ($cx-46*$k), ($cy-46*$k), (92*$k), (92*$k), 200, 140)
        $pen.Dispose()
    }

    # white divider + ring
    $w = [Math]::Max(1.2, 12*$k)
    $ring = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), ([float]$w)
    $g.DrawEllipse($ring, $lens.X, $lens.Y, $lens.Width, $lens.Height)
    $g.DrawLine($ring, $cx, ($cy-$r), $cx, ($cy+$r))

    # glossy highlight
    if ($s -ge 48) {
        $hl = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(45, 255, 255, 255))
        $g.FillEllipse($hl, ($cx-62*$k), ($cy-74*$k), (70*$k), (40*$k))
        $hl.Dispose()
    }

    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    if ($s -ge 256) {
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)   # 256px: PNG (Vista+ standard)
    } else {
        # smaller sizes: classic 32-bit DIB so every Windows/.NET API can decode them
        $bw2 = New-Object System.IO.BinaryWriter $ms
        $bw2.Write([UInt32]40); $bw2.Write([Int32]$s); $bw2.Write([Int32]($s * 2))
        $bw2.Write([UInt16]1); $bw2.Write([UInt16]32); $bw2.Write([UInt32]0)
        $maskStride = [int]([Math]::Ceiling($s / 32.0) * 4)
        $bw2.Write([UInt32]($s * $s * 4 + $maskStride * $s))
        $bw2.Write([Int32]0); $bw2.Write([Int32]0); $bw2.Write([UInt32]0); $bw2.Write([UInt32]0)
        for ($yy = $s - 1; $yy -ge 0; $yy--) {
            for ($xx = 0; $xx -lt $s; $xx++) {
                $c = $bmp.GetPixel($xx, $yy)
                $bw2.Write([byte]$c.B); $bw2.Write([byte]$c.G); $bw2.Write([byte]$c.R); $bw2.Write([byte]$c.A)
            }
        }
        $bw2.Write((New-Object byte[] ($maskStride * $s)))
        $bw2.Flush()
    }
    $pngs += ,($ms.ToArray())
    $bmp.Dispose()
}

# write ICO container
$out = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $out
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $d = $pngs[$i]
    $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32)
    $bw.Write([UInt32]$d.Length); $bw.Write([UInt32]$offset)
    $offset += $d.Length
}
foreach ($d in $pngs) { $bw.Write($d) }
$bw.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'ColorAssist.ico'), $out.ToArray())
# also a preview PNG
[System.IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'icon-preview.png'), $pngs[-1])
"ok"
