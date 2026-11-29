param([string]$OutputDirectory = 'dist\Chess Stage')

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$sdk = Join-Path $root 'vendor\webview2'
$out = if ([System.IO.Path]::IsPathRooted($OutputDirectory)) { $OutputDirectory } else { Join-Path $root $OutputDirectory }
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $compiler)) { throw 'The .NET Framework compiler was not found.' }
if (!(Test-Path (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.Core.dll'))) {
    throw 'WebView2 SDK not found. Extract the Microsoft.Web.WebView2 NuGet package into vendor\webview2.'
}
New-Item -ItemType Directory -Force -Path $out | Out-Null
$refs = @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Web.Extensions.dll',
    (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.Core.dll'),
    (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.WinForms.dll'))
$arguments = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/utf8output',
    ('/out:' + (Join-Path $out 'Chess Stage.exe')),
    ('/resource:' + (Join-Path $root 'src\tablet.css') + ',ChessStage.tablet.css'),
    ('/resource:' + (Join-Path $root 'src\bootstrap.js') + ',ChessStage.bootstrap.js'),
    ('/resource:' + (Join-Path $root 'src\desktop-timer.js') + ',ChessStage.desktop-timer.js'),
    ('/resource:' + (Join-Path $root 'src\desktop-timer.css') + ',ChessStage.desktop-timer.css'))
$arguments += $refs | ForEach-Object { '/reference:' + $_ }
$arguments += Join-Path $root 'src\Program.cs'
$arguments += Join-Path $root 'src\AudioVolume.cs'
& $compiler $arguments
if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit code $LASTEXITCODE" }
Copy-Item (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.Core.dll') $out -Force
Copy-Item (Join-Path $sdk 'lib\net462\Microsoft.Web.WebView2.WinForms.dll') $out -Force
Copy-Item (Join-Path $sdk 'runtimes\win-x64\native\WebView2Loader.dll') $out -Force
Copy-Item (Join-Path $sdk 'LICENSE.txt') (Join-Path $out 'WebView2-LICENSE.txt') -Force
Copy-Item (Join-Path $root 'README.md') (Join-Path $out 'README.txt') -Force
Write-Output "Built: $out\Chess Stage.exe"
