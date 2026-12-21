# Draws the Blimpstrap logo and writes logo.png and mimistrap.ico into the app's Assets folder.
param([string]$Out = "$PSScriptRoot\..\src\Mimistrap\Assets")
Add-Type -AssemblyName PresentationCore, PresentationFramework, WindowsBase
function Geo([string]$d) { [Windows.Media.Geometry]::Parse($d) }

function Render([int]$size) {
    $v = [Windows.Media.DrawingVisual]::new()
    $dc = $v.RenderOpen()
    $dc.PushTransform([Windows.Media.ScaleTransform]::new($size / 512, $size / 512))

    # tile
    $tile = [Windows.Media.LinearGradientBrush]::new()
    $tile.StartPoint = '0,0'; $tile.EndPoint = '1,1'
    foreach ($s in @(@('#FF9AD5', 0), @('#F0569F', 0.5), @('#A92A86', 1))) {
        $tile.GradientStops.Add([Windows.Media.GradientStop]::new([Windows.Media.ColorConverter]::ConvertFromString($s[0]), $s[1]))
    }
    $dc.PushTransform([Windows.Media.RotateTransform]::new(15, 256, 256))
    $dc.DrawRoundedRectangle($tile, $null, [Windows.Rect]::new(58, 58, 396, 396), 62, 62)
    $dc.Pop()

    # airship seen from the side: long round hull, cross-shaped tail, cabin hanging below it
    $dc.PushTransform([Windows.Media.MatrixTransform]::new(0.832, -0.117, 0.117, 0.832, 16, 78))   # 84 %, nose 8 degrees up, centred
    $white = [Windows.Media.Brushes]::White
    $cut = [Windows.Media.SolidColorBrush]::new([Windows.Media.ColorConverter]::ConvertFromString('#DD4796'))
    $round = [Windows.Media.Pen]::new($white, 12); $round.LineJoin = 'Round'
    $dc.DrawGeometry($white, $round, (Geo 'M 128,190 L 92,146 L 146,146 L 196,190 Z'))   # upper fin
    $dc.DrawGeometry($white, $round, (Geo 'M 128,276 L 92,320 L 146,320 L 196,276 Z'))   # lower fin
    $dc.DrawEllipse($white, $null, [Windows.Point]::new(262, 233), 172, 82)
    if ($size -ge 32) {
        $w = if ($size -ge 64) { 9 } else { 14 }
        $line = [Windows.Media.Pen]::new($cut, $w); $line.StartLineCap = 'Round'; $line.EndLineCap = 'Round'
        $dc.DrawLine($line, [Windows.Point]::new(76, 233), [Windows.Point]::new(168, 233))   # middle fin, seen edge on
        $dc.DrawGeometry($null, $line, (Geo 'M 208,174 Q 238,233 208,292'))                     # hull panels
        $dc.DrawGeometry($null, $line, (Geo 'M 322,172 Q 352,233 322,294'))
    }
    $dc.DrawRoundedRectangle($white, $null, [Windows.Rect]::new(218, 330, 100, 38), 16, 16)   # cabin
    $strut = [Windows.Media.Pen]::new($white, 11)
    $dc.DrawLine($strut, [Windows.Point]::new(238, 308), [Windows.Point]::new(238, 334))
    $dc.DrawLine($strut, [Windows.Point]::new(298, 308), [Windows.Point]::new(298, 334))
    if ($size -ge 64) { foreach ($x in 240, 268, 296) { $dc.DrawEllipse($cut, $null, [Windows.Point]::new($x, 349), 7, 7) } }
    $dc.Pop(); $dc.Pop(); $dc.Close()
    $bmp = [Windows.Media.Imaging.RenderTargetBitmap]::new($size, $size, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
    $bmp.Render($v)
    $enc = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $ms = [IO.MemoryStream]::new(); $enc.Save($ms); , $ms.ToArray()
}

[IO.File]::WriteAllBytes("$Out\logo.png", (Render 512))
$sizes = 16, 24, 32, 48, 64, 128, 256
$images = @{}; foreach ($s in $sizes) { $images[$s] = Render $s }
$f = [IO.BinaryWriter]::new([IO.File]::Create("$Out\mimistrap.ico"))
$f.Write([uint16]0); $f.Write([uint16]1); $f.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
foreach ($s in $sizes) {
    $b = if ($s -eq 256) { 0 } else { $s }
    $f.Write([byte]$b); $f.Write([byte]$b); $f.Write([uint16]0); $f.Write([uint16]1); $f.Write([uint16]32)
    $f.Write([uint32]$images[$s].Length); $f.Write([uint32]$offset); $offset += $images[$s].Length
}
foreach ($s in $sizes) { $f.Write([byte[]]$images[$s]) }
$f.Close()
