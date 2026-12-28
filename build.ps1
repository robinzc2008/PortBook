param([switch]$SelfTest,[switch]$SideBySide)
$ErrorActionPreference = 'Stop'
$fxRoot = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $fxRoot 'csc.exe'
$refs = 'WindowsBase','PresentationFramework','PresentationCore' | ForEach-Object { "/r:$fxRoot\WPF\$_.dll" }
$sdk = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata" -Directory |
  Where-Object { $_.Name -like '10.*' } | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (!$sdk) {throw 'Windows SDK required'}
$refs += @("/r:$($sdk.FullName)\Windows.winmd", "/r:$fxRoot\System.Runtime.WindowsRuntime.dll", "/r:$fxRoot\System.Runtime.dll", "/r:$fxRoot\System.Runtime.InteropServices.WindowsRuntime.dll")
$out = Join-Path $PSScriptRoot 'dist'
if ($SideBySide) { $out = Join-Path $out 'preview' }
New-Item -ItemType Directory -Path $out -Force | Out-Null
$OutputName = Join-Path $out 'PortBook.exe'
# Embed a multi-resolution icon so Windows can choose the closest scale.
Add-Type -AssemblyName PresentationCore,WindowsBase
$icon = Join-Path $out 'PortBook.ico'
$sizes = 16,20,24,32,40,48,64,128,256
$writer = [IO.BinaryWriter]::new([IO.File]::Create($icon))
try {
  $writer.Write([uint16]0)
  $writer.Write([uint16]1)
  $writer.Write([uint16]$sizes.Count)
  $images = [Collections.Generic.List[byte[]]]::new()
  $offset = 6 + 16 * $sizes.Count
  foreach ($size in $sizes) {
    $drawing = [Windows.Media.DrawingVisual]::new()
    $dc = $drawing.RenderOpen()
    $dc.PushTransform([Windows.Media.ScaleTransform]::new($size / 33, $size / 33))
    $fill = [Windows.Media.LinearGradientBrush]::new([Windows.Media.ColorConverter]::ConvertFromString('#419CFF'),[Windows.Media.ColorConverter]::ConvertFromString('#0658DB'),90)
    $dc.DrawRoundedRectangle($fill,$null,[Windows.Rect]::new(0,0,33,33),8,8)
    $dc.DrawGeometry([Windows.Media.Brushes]::LightBlue,$null,[Windows.Media.Geometry]::Parse('M5,8 Q11,8 15.5,11 V26 Q11,23 5,23 Z'))
    $dc.DrawGeometry([Windows.Media.Brushes]::White,$null,[Windows.Media.Geometry]::Parse('M28,8 Q22,8 17.5,11 V26 Q22,23 28,23 Z'))
    $dc.Pop()
    $dc.Close()
    $bmp = [Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bmp.Render($drawing)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $buffer = [IO.MemoryStream]::new()
    try { $encoder.Save($buffer); $png = $buffer.ToArray() } finally { $buffer.Dispose() }
    $images.Add($png)
    $writer.Write([byte]($size % 256))
    $writer.Write([byte]($size % 256))
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write([uint32]$png.Length)
    $writer.Write([uint32]$offset)
    $offset += $png.Length
  }
  foreach ($png in $images) { $writer.Write($png) }
} finally { $writer.Dispose() }
$refs += "/win32icon:$icon"
$refs += @('/r:System.Drawing.dll','/r:System.Windows.Forms.dll')
if ($SelfTest) {
  $OutputName = Join-Path $out 'Tests.exe'
  $refs += @('/main:Tests',(Join-Path $PSScriptRoot 'tests\Tests.cs'))
}
Push-Location (Join-Path $PSScriptRoot 'src')
try {
  & $compiler /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ "/out:$OutputName" /r:System.Xaml.dll /r:System.Security.dll /r:System.Web.Extensions.dll @refs /resource:Theme.xaml,Theme.xaml /resource:certd_status.py,certd_status.py /resource:docker_sites.py,docker_sites.py /win32manifest:app.manifest *.cs
  if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
} finally { Pop-Location }
