# Draws the DeskHaven logo as vectors and writes Assets\ (app icon, logo, installer images).
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase
$assets = Join-Path (Split-Path $PSScriptRoot) 'Assets'
New-Item -ItemType Directory -Force $assets | Out-Null

function Brush($hex) { [Windows.Media.BrushConverter]::new().ConvertFromString($hex) }
$tile = Brush '#101A30'; $blue = Brush '#0DADD0'; $orange = Brush '#FFB04A'

# coordinates on a 474 x 474 tile
$folder = [Windows.Media.Geometry]::Parse('M74,114 C74,96 88,82 106,82 L180,82 C187,82 192,85 197,89 L232,120 L355,120 C380,122 394,142 394,173 C389,166 382,163 374,163 L252,163 C196,163 159,210 159,268 L158,360 C158,372 161,380 166,386 L106,386 C88,386 74,372 74,354 Z')
$card = [Windows.Media.Geometry]::Parse('M187,254 C187,220 214,193 248,193 L372,193 C385,193 394,202 394,215 L394,324 C394,358 367,386 333,386 L209,386 C196,386 187,377 187,364 Z')

function Draw-Logo($dc, [double]$x, [double]$y, [double]$size, [double]$zoom = 1) {
    $dc.PushTransform([Windows.Media.TranslateTransform]::new($x, $y))
    $dc.PushTransform([Windows.Media.ScaleTransform]::new($size / 474, $size / 474))
    $dc.DrawRoundedRectangle($tile, $null, [Windows.Rect]::new(0, 0, 474, 474), 68, 68)
    $dc.PushTransform([Windows.Media.ScaleTransform]::new($zoom, $zoom, 234, 234))
    $dc.DrawGeometry($blue, $null, $folder)
    $dc.DrawGeometry($orange, $null, $card)
    $dc.Pop(); $dc.Pop(); $dc.Pop()
}

function Render([int]$w, [int]$h, [scriptblock]$paint) {
    $visual = [Windows.Media.DrawingVisual]::new()
    $dc = $visual.RenderOpen()
    & $paint $dc
    $dc.Close()
    $bmp = [Windows.Media.Imaging.RenderTargetBitmap]::new($w, $h, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
    $bmp.Render($visual)
    $enc = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $ms = [IO.MemoryStream]::new()
    $enc.Save($ms)
    , $ms.ToArray()
}

# app icon: one PNG frame per size; small sizes get a slightly larger folder
$sizes = 16, 20, 24, 32, 40, 48, 64, 96, 128, 256
$frames = foreach ($s in $sizes) {
    $zoom = if ($s -le 24) { 1.18 } elseif ($s -le 48) { 1.08 } else { 1 }
    , (Render $s $s { param($dc) Draw-Logo $dc 0 0 $s $zoom })
}
$out = [IO.MemoryStream]::new()
$bw = [IO.BinaryWriter]::new($out)
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dim = [byte]($sizes[$i] % 256)
    $bw.Write($dim); $bw.Write($dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32)
    $bw.Write([uint32]$frames[$i].Length); $bw.Write([uint32]$offset)
    $offset += $frames[$i].Length
}
foreach ($f in $frames) { $bw.Write([byte[]]$f) }
[IO.File]::WriteAllBytes("$assets\DeskHaven.ico", $out.ToArray())

[IO.File]::WriteAllBytes("$assets\logo.png", (Render 512 512 { param($dc) Draw-Logo $dc 0 0 512 }))
[IO.File]::WriteAllBytes("$assets\wizard-small.png", (Render 220 220 { param($dc) Draw-Logo $dc 0 0 220 }))

# installer side image: logo with the two-colored name
[IO.File]::WriteAllBytes("$assets\wizard-large.png", (Render 410 785 {
    param($dc)
    $dc.DrawRectangle((Brush '#0A0F1C'), $null, [Windows.Rect]::new(0, 0, 410, 785))
    Draw-Logo $dc 85 220 240
    $face = [Windows.Media.Typeface]::new([Windows.Media.FontFamily]::new('Segoe UI'), [Windows.FontStyles]::Normal, [Windows.FontWeights]::Bold, [Windows.FontStretches]::Normal)
    $text = [Windows.Media.FormattedText]::new('DeskHaven', [Globalization.CultureInfo]::InvariantCulture, [Windows.FlowDirection]::LeftToRight, $face, 58, [Windows.Media.Brushes]::White, 1.0)
    $text.SetForegroundBrush((Brush '#F5761A'), 4, 5)
    $dc.DrawText($text, [Windows.Point]::new((410 - $text.Width) / 2, 485))
}))
Get-ChildItem $assets | Select-Object Name, Length
