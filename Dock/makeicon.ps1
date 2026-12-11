Add-Type -AssemblyName System.Drawing

function New-DockIconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)
    $s = $size / 256.0

    $pad = 8 * $s
    $w = $size - 2 * $pad
    $r = $w * 0.22
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc($pad, $pad, $r * 2, $r * 2, 180, 90)
    $path.AddArc($pad + $w - $r * 2, $pad, $r * 2, $r * 2, 270, 90)
    $path.AddArc($pad + $w - $r * 2, $pad + $w - $r * 2, $r * 2, $r * 2, 0, 90)
    $path.AddArc($pad, $pad + $w - $r * 2, $r * 2, $r * 2, 90, 90)
    $path.CloseFigure()

    $br = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        ([System.Drawing.Point]::new(0, [int]$pad)), ([System.Drawing.Point]::new(0, [int]($pad + $w))),
        [System.Drawing.Color]::FromArgb(255, 44, 49, 60), [System.Drawing.Color]::FromArgb(255, 16, 18, 25))
    $g.FillPath($br, $path)

    $hl = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        ([System.Drawing.Point]::new(0, [int]$pad)), ([System.Drawing.Point]::new(0, [int]($pad + $w))),
        [System.Drawing.Color]::FromArgb(60, 255, 255, 255), [System.Drawing.Color]::FromArgb(0, 255, 255, 255))
    $g.FillPath($hl, $path)

    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(60, 255, 255, 255)), ([float](1.5 * $s))
    $g.DrawPath($pen, $path)

    $pillW = $w * 0.70
    $pillH = $w * 0.26
    $pillX = $pad + ($w - $pillW) / 2
    $pillY = $pad + $w - $pillH - ($w * 0.13)
    $pp = New-Object System.Drawing.Drawing2D.GraphicsPath
    $pp.AddArc([float]$pillX, [float]$pillY, [float]$pillH, [float]$pillH, 90, 180)
    $pp.AddArc([float]($pillX + $pillW - $pillH), [float]$pillY, [float]$pillH, [float]$pillH, 270, 180)
    $pp.CloseFigure()
    $pb = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(200, 232, 236, 244))
    $g.FillPath($pb, $pp)

    $cell = $pillH * 0.52
    $gap = ($pillW - 4 * $cell) / 5
    for ($i = 0; $i -lt 4; $i++) {
        $x = $pillX + $gap * ($i + 1) + $cell * $i
        $y = $pillY + ($pillH - $cell) / 2
        $cr = $cell * 0.22
        $cp = New-Object System.Drawing.Drawing2D.GraphicsPath
        $cp.AddArc([float]$x, [float]$y, [float]($cr * 2), [float]($cr * 2), 180, 90)
        $cp.AddArc([float]($x + $cell - $cr * 2), [float]$y, [float]($cr * 2), [float]($cr * 2), 270, 90)
        $cp.AddArc([float]($x + $cell - $cr * 2), [float]($y + $cell - $cr * 2), [float]($cr * 2), [float]($cr * 2), 0, 90)
        $cp.AddArc([float]$x, [float]($y + $cell - $cr * 2), [float]($cr * 2), [float]($cr * 2), 90, 90)
        $cp.CloseFigure()
        $cb = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 250, 251, 253))
        $g.FillPath($cb, $cp)
        $cb.Dispose(); $cp.Dispose()
    }

    $g.Dispose()
    $br.Dispose(); $hl.Dispose(); $pen.Dispose(); $pb.Dispose()
    return $bmp
}

$outDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs = @()
foreach ($s in $sizes) {
    $bmp = New-DockIconBitmap $s
    $p = Join-Path $outDir ("icon_" + $s + ".png")
    $bmp.Save($p, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    $pngs += , @($s, $p)
}

$ms2 = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $ms2
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$pngs.Count)
$off = 6 + 16 * $pngs.Count
foreach ($item in $pngs) {
    $sz = [int]$item[0]
    $bytes = [System.IO.File]::ReadAllBytes($item[1])
    $dim = if ($sz -ge 256) { 0 } else { $sz }
    $bw.Write([byte]$dim); $bw.Write([byte]$dim)
    $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32)
    $bw.Write([UInt32]$bytes.Length)
    $bw.Write([UInt32]$off)
    $off += $bytes.Length
}
foreach ($item in $pngs) {
    $bw.Write([System.IO.File]::ReadAllBytes($item[1]))
}
$bw.Flush()
$icoPath = Join-Path $outDir "dock.ico"
[System.IO.File]::WriteAllBytes($icoPath, $ms2.ToArray())
$bw.Dispose(); $ms2.Dispose()
"ico written: $icoPath ($((Get-Item $icoPath).Length) bytes)"
