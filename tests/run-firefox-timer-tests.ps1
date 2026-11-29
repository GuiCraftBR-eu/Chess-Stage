$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$sdk = Join-Path $root 'vendor\webview2'
$out = Join-Path $root 'build\firefox-timer-tests'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$refs = @('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll',
    (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.Core.dll'),
    (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.WinForms.dll'))
$compilerArgs = @('/nologo','/target:exe','/platform:x64','/utf8output',('/out:' + (Join-Path $out 'FirefoxTimerTests.exe')))
$compilerArgs += $refs | ForEach-Object { '/reference:' + $_ }
$compilerArgs += Join-Path $PSScriptRoot 'FirefoxTimerTests.cs'
& $compiler $compilerArgs
if ($LASTEXITCODE -ne 0) { throw "Timer test compilation failed: $LASTEXITCODE" }
Copy-Item (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.Core.dll') $out -Force
Copy-Item (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.WinForms.dll') $out -Force
Copy-Item (Join-Path $sdk 'runtimes\win-x64\native\WebView2Loader.dll') $out -Force
& (Join-Path $out 'FirefoxTimerTests.exe') $root
if ($LASTEXITCODE -ne 0) { throw "Firefox timer tests failed: $LASTEXITCODE" }
