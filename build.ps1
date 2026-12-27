param([switch]$SelfTest)
$ErrorActionPreference = 'Stop'
$fxRoot = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $fxRoot 'csc.exe'
$refs = 'WindowsBase','PresentationFramework','PresentationCore' | ForEach-Object { "/r:$fxRoot\WPF\$_.dll" }
$sdk = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata" -Directory |
  Where-Object { $_.Name -like '10.*' } | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (!$sdk) {throw 'Windows SDK required'}
$refs += @("/r:$($sdk.FullName)\Windows.winmd", "/r:$fxRoot\System.Runtime.WindowsRuntime.dll", "/r:$fxRoot\System.Runtime.dll", "/r:$fxRoot\System.Runtime.InteropServices.WindowsRuntime.dll")
$out = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Path $out -Force | Out-Null
$OutputName = Join-Path $out 'PortBook.exe'
if ($SelfTest) {
  $OutputName = Join-Path $out 'Tests.exe'
  $refs += @('/main:Tests',(Join-Path $PSScriptRoot 'tests\Tests.cs'))
}
Push-Location (Join-Path $PSScriptRoot 'src')
try {
  & $compiler /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ "/out:$OutputName" /r:System.Xaml.dll /r:System.Security.dll /r:System.Web.Extensions.dll @refs /resource:Theme.xaml,Theme.xaml /resource:certd_status.py,certd_status.py /resource:docker_sites.py,docker_sites.py /win32manifest:app.manifest *.cs
  if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
} finally { Pop-Location }
