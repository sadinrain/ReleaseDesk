using namespace System.Windows
using namespace System.Windows.Media
using namespace System.Windows.Media.Imaging
Add-Type -AssemblyName PresentationCore
$ErrorActionPreference='Stop'
$sizes=16,20,24,32,40,48,64,96,128,256
$stream=[IO.MemoryStream]::new()
$ico=[IO.BinaryWriter]::new($stream)
$ico.Write([uint16]0);$ico.Write([uint16]1);$ico.Write([uint16]$sizes.Count)
$offset=6+16*$sizes.Count
$frames=@()
foreach($n in $sizes){
 $v=[DrawingVisual]::new()
 $ctx=$v.RenderOpen()
 $ctx.PushTransform([ScaleTransform]::new($n/256,$n/256))
 $bg=[LinearGradientBrush]::new([Color]'#264F92',[Color]'#091935',57)
 $ctx.DrawRoundedRectangle($bg,[Pen]::new([SolidColorBrush]::new([Color]'#31578B'),1),[Rect]::new(3,3,250,250),67,67)
 $fg=[LinearGradientBrush]::new([Color]'#8BFFDE',[Color]'#22EDA2',55)
 $fg.MappingMode='Absolute';$fg.StartPoint=[Point]::new(65,25);$fg.EndPoint=[Point]::new(145,220)
 $ctx.DrawGeometry($fg,$null,[Geometry]::Parse('M 80 73 L 108 73 Q 110 100 136 100 L 163 100 V 126 H 136 Q 119 126 108 140 V 177 H 127 Q 136 177 131 185 L 100 225 Q 94 232 88 225 L 57 185 Q 52 177 61 177 H 80 Z'))
 foreach($pt in ([Point]::new(94,56),[Point]::new(176,113))){
 $ctx.DrawEllipse($fg,$null,$pt,28,28)
 $ctx.DrawEllipse([SolidColorBrush]::new([Color]'#163365'),$null,$pt,12,12)
 }
 $ctx.Pop();$ctx.Close()
 $bmp=[RenderTargetBitmap]::new($n,$n,96,96,[PixelFormats]::Pbgra32);$bmp.Render($v)
 $png=[PngBitmapEncoder]::new();$png.Frames.Add([BitmapFrame]::Create($bmp));$m=[IO.MemoryStream]::new();$png.Save($m)
 $frames+=,($m.ToArray())
 if($n -eq 256){[IO.File]::WriteAllBytes("$PSScriptRoot\Logo.png",$m.ToArray())}
 $ico.Write([byte]($n%256));$ico.Write([byte]($n%256));$ico.Write([uint16]0);$ico.Write([uint16]1);$ico.Write([uint16]32);$ico.Write([int]$m.Length);$ico.Write([int]$offset);$offset+=$m.Length
}
foreach($bytes in $frames){$ico.Write([byte[]]$bytes)}
[IO.File]::WriteAllBytes("$PSScriptRoot\ReleaseDesk.ico",$stream.ToArray())
