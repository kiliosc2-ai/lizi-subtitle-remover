$ErrorActionPreference = 'Stop'
$base = $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs = @('System.dll','System.Core.dll','System.Web.Extensions.dll','System.Xaml.dll','WPF\WindowsBase.dll','System.Drawing.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll') | ForEach-Object { '/reference:' + (Join-Path $framework $_) }
New-Item -ItemType Directory -Force -Path (Join-Path $base 'dist') | Out-Null
$sources = Get-ChildItem -LiteralPath (Join-Path $base 'src') -Filter '*.cs' | Select-Object -ExpandProperty FullName
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /platform:x64 /optimize+ /utf8output "/out:$base\dist\栗子去字幕.exe" "/win32manifest:$base\src\app.manifest" "/win32icon:$base\src\app.ico" "/resource:$base\src\MainWindow.xaml,MainWindow.xaml" "/resource:$base\src\avatar.png,avatar.png" "/resource:$base\src\app.ico,app.ico" @refs @sources
if ($LASTEXITCODE -ne 0) { throw '编译失败' }
Copy-Item -LiteralPath (Join-Path $base 'src\lama_inpaint.py') -Destination (Join-Path $base 'dist\lama_inpaint.py') -Force
Copy-Item -LiteralPath (Join-Path $base 'src\gpu_runtime.py'),(Join-Path $base 'src\temporal_inpaint.py') -Destination (Join-Path $base 'dist') -Force
Write-Output '编译成功：dist\栗子去字幕.exe'
