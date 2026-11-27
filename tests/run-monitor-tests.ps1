$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$sdk = Join-Path $root 'vendor\webview2'
$out = Join-Path $root 'build\monitor-tests'
$data = Join-Path $out 'data'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Force -Path $out, $data | Out-Null
$refs = @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Web.Extensions.dll',
    (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.Core.dll'),
    (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.WinForms.dll'))
$argsForCompiler = @('/nologo', '/target:winexe', '/platform:x64', '/define:WINDOW_TEST',
    '/main:ChessStage.MonitorPlacementTests', ('/out:' + (Join-Path $out 'monitor-tests.exe')))
$argsForCompiler += $refs | ForEach-Object { '/reference:' + $_ }
$argsForCompiler += @( (Join-Path $root 'src\Program.cs'), (Join-Path $root 'src\AudioVolume.cs'), (Join-Path $PSScriptRoot 'MonitorPlacementTests.cs') )
& $compiler $argsForCompiler
if ($LASTEXITCODE -ne 0) { throw "Test compilation failed: $LASTEXITCODE" }
Copy-Item (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.Core.dll') $out -Force
Copy-Item (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.WinForms.dll') $out -Force
Copy-Item (Join-Path $sdk 'runtimes\win-x64\native\WebView2Loader.dll') $out -Force
$env:CHESSSTAGE_DATA_DIR = $data
$env:CHESSSTAGE_MONITOR_REPORT = Join-Path $out 'report.txt'
$testProcess = Start-Process -FilePath (Join-Path $out 'monitor-tests.exe') -WindowStyle Hidden -PassThru -Wait
if (Test-Path $env:CHESSSTAGE_MONITOR_REPORT) { Get-Content $env:CHESSSTAGE_MONITOR_REPORT }
if ($testProcess.ExitCode -ne 0) { throw "Monitor tests failed: $($testProcess.ExitCode)" }
