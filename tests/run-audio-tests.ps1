$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'build\audio-tests'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Force -Path $out | Out-Null
& $compiler /nologo /target:exe /platform:x64 ("/out:" + (Join-Path $out 'AudioVolumeTests.exe')) (Join-Path $root 'src\AudioVolume.cs') (Join-Path $PSScriptRoot 'AudioVolumeTests.cs')
if ($LASTEXITCODE -ne 0) { throw "Audio test compilation failed: $LASTEXITCODE" }
& (Join-Path $out 'AudioVolumeTests.exe')
if ($LASTEXITCODE -ne 0) { throw "Audio tests failed: $LASTEXITCODE" }
