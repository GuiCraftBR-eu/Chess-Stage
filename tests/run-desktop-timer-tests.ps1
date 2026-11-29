param([string]$LiveUrl = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$sdk = Join-Path $root 'vendor\webview2'
$out = Join-Path $root 'build\desktop-timer-tests'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$refs = @('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll',
    (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.Core.dll'),
    (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.WinForms.dll'))
$compilerArgs = @('/nologo','/target:exe','/platform:x64','/utf8output',('/out:' + (Join-Path $out 'DesktopTimerTests.exe')))
$compilerArgs += $refs | ForEach-Object { '/reference:' + $_ }
$compilerArgs += Join-Path $PSScriptRoot 'DesktopTimerTests.cs'
& $compiler $compilerArgs
if ($LASTEXITCODE -ne 0) { throw "Timer test compilation failed: $LASTEXITCODE" }
Copy-Item (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.Core.dll') $out -Force
Copy-Item (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.WinForms.dll') $out -Force
Copy-Item (Join-Path $sdk 'runtimes\win-x64\native\WebView2Loader.dll') $out -Force
& (Join-Path $out 'DesktopTimerTests.exe') $root $LiveUrl
if ($LASTEXITCODE -ne 0) { throw "Desktop timer tests failed: $LASTEXITCODE" }
