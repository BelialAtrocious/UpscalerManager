<#: Reproduce the local fork's PNG and multi-resolution PNG-backed Windows icon. No external graphics tools. #>
param([string]$OutputDirectory = '')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
if(!$OutputDirectory) { $OutputDirectory = Join-Path (Split-Path $PSScriptRoot -Parent) 'src\Upshift.App\Assets' }
New-Item -ItemType Directory -Force $OutputDirectory | Out-Null
function Rounded([single]$x,[single]$y,[single]$w,[single]$h,[single]$radius) {
 $p=New-Object Drawing.Drawing2D.GraphicsPath
 $d=2*$radius
 $p.AddArc($x,$y,$d,$d,180,90); $p.AddArc(($x+$w-$d),$y,$d,$d,270,90)
 $p.AddArc(($x+$w-$d),($y+$h-$d),$d,$d,0,90); $p.AddArc($x,($y+$h-$d),$d,$d,90,90)
 $p.CloseFigure(); return ,$p
}
$images=@()
foreach($size in @(16,24,32,48,64,128,256)) {
 $bitmap=New-Object Drawing.Bitmap($size,$size)
 $g=[Drawing.Graphics]::FromImage($bitmap)
 $g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias
 $g.ScaleTransform(($size/64.0),($size/64.0))
 $background=New-Object Drawing.SolidBrush([Drawing.ColorTranslator]::FromHtml('#11182b'))
 $shape=Rounded 1 1 62 62 14
 $g.FillPath($background,$shape); $shape.Dispose()
 foreach($frame in @(@(11,34,18,18,3,'#a78bfa'),@(17,25,23,23,3,'#818cf8'),@(23,14,29,29,4,'#38bdf8'))) {
  $shape=Rounded $frame[0] $frame[1] $frame[2] $frame[3] $frame[4]
  $g.FillPath($background,$shape)
  $pen=New-Object Drawing.Pen([Drawing.ColorTranslator]::FromHtml($frame[5]),3)
  $g.DrawPath($pen,$shape); $shape.Dispose(); $pen.Dispose()
 }
 $pen=New-Object Drawing.Pen([Drawing.ColorTranslator]::FromHtml('#f8fafc'),3.5)
 $pen.StartCap=[Drawing.Drawing2D.LineCap]::Round; $pen.EndCap=[Drawing.Drawing2D.LineCap]::Round
 $pen.LineJoin=[Drawing.Drawing2D.LineJoin]::Round
 $g.DrawLine($pen,32,33,51,14); $g.DrawLine($pen,39,14,51,14); $g.DrawLine($pen,51,14,51,26)
 $buffer=New-Object IO.MemoryStream
 $bitmap.Save($buffer,[Drawing.Imaging.ImageFormat]::Png)
 $images+=,@{Size=$size; Bytes=$buffer.ToArray()}
 if($size -eq 256) { $bitmap.Save((Join-Path $OutputDirectory 'UpscalerManager.png'),[Drawing.Imaging.ImageFormat]::Png) }
 $buffer.Dispose(); $pen.Dispose(); $background.Dispose(); $g.Dispose(); $bitmap.Dispose()
}
$stream=[IO.File]::Create((Join-Path $OutputDirectory 'UpscalerManager.ico'))
$writer=New-Object IO.BinaryWriter($stream)
try {
 $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$images.Count)
 $offset=6+16*$images.Count
 foreach($image in $images) {
  $dimension=if($image.Size -eq 256) { 0 } else { $image.Size }
  $writer.Write([byte]$dimension); $writer.Write([byte]$dimension); $writer.Write([byte]0); $writer.Write([byte]0)
  $writer.Write([uint16]1); $writer.Write([uint16]32); $writer.Write([uint32]$image.Bytes.Length); $writer.Write([uint32]$offset)
  $offset+=$image.Bytes.Length
 }
 foreach($image in $images) { $writer.Write([byte[]]$image.Bytes) }
}
finally { $writer.Dispose(); $stream.Dispose() }
Write-Output 'Generated UpscalerManager.ico (7 sizes) and UpscalerManager.png.'
