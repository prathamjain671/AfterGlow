$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$path=Join-Path $PSScriptRoot '..\src\Afterglow.App\Afterglow.ico'
$writer=[IO.BinaryWriter]::new([IO.File]::Create($path))
try {
  $sizes=16,24,32,48,64,128,256
  $writer.Write([uint16]0)
  $writer.Write([uint16]1)
  $writer.Write([uint16]$sizes.Length)
  $offset=6+16*$sizes.Length
  $data=@()
  foreach($n in $sizes){
    $image=[Drawing.Bitmap]::new($n,$n)
    $g=[Drawing.Graphics]::FromImage($image)
    $g.SmoothingMode='AntiAlias'
    $g.ScaleTransform($n/256.0,$n/256.0)
    $g.FillEllipse([Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(21,17,32)),3,3,250,250)
    $brush=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(28,32),[Drawing.Point]::new(222,224),[Drawing.Color]::FromArgb(255,214,117),[Drawing.Color]::FromArgb(245,65,145))
    $pen=[Drawing.Pen]::new($brush,20)
    $pen.StartCap=$pen.EndCap='Round'
    $g.DrawArc($pen,23,23,210,210,4,290)
    $star=[Drawing.Drawing2D.GraphicsPath]::new()
    $star.AddBezier(131,44,138,108,153,118,211,127)
    $star.AddBezier(211,127,151,136,138,152,131,212)
    $star.AddBezier(131,212,119,151,107,137,48,127)
    $star.AddBezier(48,127,108,117,119,106,131,44)
    $g.FillPath($brush,$star)
    $g.FillEllipse([Drawing.Brushes]::MistyRose,193,38,36,36)
    $m=[IO.MemoryStream]::new()
    $image.Save($m,[Drawing.Imaging.ImageFormat]::Png)
    $data+=,($m.ToArray())
    $writer.Write([byte]($n%256))
    $writer.Write([byte]($n%256))
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write([int]$m.Length)
    $writer.Write([int]$offset)
    $offset+=$m.Length
    $m.Dispose()
    $pen.Dispose()
    $star.Dispose()
    $brush.Dispose()
    $g.Dispose()
    $image.Dispose()
  }
  foreach($bytes in $data){$writer.Write([byte[]]$bytes)}
} finally {$writer.Dispose()}
