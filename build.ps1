param([string]$Out = "dist\K20Setup.exe")
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
New-Item -ItemType Directory -Force (Split-Path $Out -Parent) | Out-Null
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpf = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF"
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& $csc /nologo /target:winexe /platform:anycpu `
  /win32manifest:"$root\src\app.manifest" `
  /r:"$wpf\PresentationFramework.dll" /r:"$wpf\PresentationCore.dll" /r:"$wpf\WindowsBase.dll" `
  /r:"$fx\System.Xaml.dll" /r:"$fx\System.IO.Compression.dll" /r:"$fx\System.IO.Compression.FileSystem.dll" /r:"$fx\System.Web.Extensions.dll" `
  /resource:"$root\src\MainWindow.xaml",MainWindow.xaml `
  /resource:"$root\src\device.png",device.png `
  /out:"$root\$Out" "$root\src\Installer.cs"
if ($LASTEXITCODE -ne 0) { throw "compile failed" }
Write-Host "built $root\$Out"
