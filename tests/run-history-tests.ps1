$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$sdk = Join-Path $root 'vendor\webview2'
$out = Join-Path $root 'build\history-tests'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$refs = @('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll',
    (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.Core.dll'),
    (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.WinForms.dll'))
$argsForCompiler = @('/nologo','/target:exe','/platform:x64','/utf8output',('/out:' + (Join-Path $out 'MoveHistoryTests.exe')))
$argsForCompiler += $refs | ForEach-Object { '/reference:' + $_ }
$argsForCompiler += Join-Path $PSScriptRoot 'MoveHistoryTests.cs'
& $compiler $argsForCompiler
if ($LASTEXITCODE -ne 0) { throw "Compilation failed: $LASTEXITCODE" }
Copy-Item (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.Core.dll') $out -Force
Copy-Item (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.WinForms.dll') $out -Force
Copy-Item (Join-Path $sdk 'runtimes\win-x64\native\WebView2Loader.dll') $out -Force
& (Join-Path $out 'MoveHistoryTests.exe') (Join-Path $root 'src\tablet.css') (Join-Path $root 'src\bootstrap.js') (Join-Path $out 'profile') (Join-Path $out 'fixture')
if ($LASTEXITCODE -ne 0) { throw "Move history tests failed: $LASTEXITCODE" }
