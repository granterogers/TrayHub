# Draws the tray icons (white for a dark taskbar, black for a light one) and the program icon.
# Run it only when the artwork changes; the .ico files are committed.
Add-Type -AssemblyName System.Drawing
$out = Join-Path $PSScriptRoot '..\src\TrayHub.App\Assets'
New-Item -ItemType Directory -Force $out | Out-Null

function New-Hub([int]$size, [Drawing.Color]$ink, $back) {
    $bmp = [Drawing.Bitmap]::new($size, $size, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([Drawing.Color]::Transparent)
    $scale = 1.0
    if ($null -ne $back) {
        $b = [Drawing.SolidBrush]::new($back); $g.FillEllipse($b, 0, 0, $size - 1, $size - 1); $b.Dispose(); $scale = 0.72
    }
    $c = $size / 2.0; $reach = 0.34 * $size * $scale; $dot = 0.125 * $size * $scale; $hub = 0.17 * $size * $scale
    $brush = [Drawing.SolidBrush]::new($ink); $pen = [Drawing.Pen]::new($ink, [float](0.085 * $size * $scale))
    foreach ($deg in -90, 30, 150) {
        $x = $c + $reach * [Math]::Cos($deg * [Math]::PI / 180); $y = $c + $reach * [Math]::Sin($deg * [Math]::PI / 180) + 0.05 * $size * $scale
        $g.DrawLine($pen, [float]$c, [float]($c + 0.05 * $size * $scale), [float]$x, [float]$y)
        $g.FillEllipse($brush, [float]($x - $dot), [float]($y - $dot), [float](2 * $dot), [float](2 * $dot))
    }
    $g.FillEllipse($brush, [float]($c - $hub), [float]($c - $hub + 0.05 * $size * $scale), [float](2 * $hub), [float](2 * $hub))
    $pen.Dispose(); $brush.Dispose(); $g.Dispose()
    return $bmp
}

function Save-Ico([string]$name, [int[]]$sizes, [Drawing.Color]$ink, $back) {
    $images = foreach ($s in $sizes) {
        $bmp = New-Hub $s $ink $back; $ms = [IO.MemoryStream]::new(); $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
        , $ms.ToArray()
    }
    $file = [IO.MemoryStream]::new(); $w = [IO.BinaryWriter]::new($file)
    $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $side = [byte]($sizes[$i] % 256)
        $w.Write($side); $w.Write($side); $w.Write([byte]0); $w.Write([byte]0); $w.Write([uint16]1); $w.Write([uint16]32)
        $w.Write([uint32]$images[$i].Length); $w.Write([uint32]$offset); $offset += $images[$i].Length
    }
    foreach ($image in $images) { $w.Write([byte[]]$image) }
    [IO.File]::WriteAllBytes((Join-Path $out $name), $file.ToArray()); $w.Dispose()
}

$tray = 16, 20, 24, 28, 32, 40, 48, 64
Save-Ico 'tray-dark.ico' $tray ([Drawing.Color]::White) $null
Save-Ico 'tray-light.ico' $tray ([Drawing.Color]::Black) $null
Save-Ico 'app.ico' @(16, 24, 32, 48, 64, 128, 256) ([Drawing.Color]::White) ([Drawing.Color]::FromArgb(255, 60, 60, 60))
