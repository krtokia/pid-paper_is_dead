$ErrorActionPreference = 'Stop'
$out = Join-Path $PSScriptRoot '..\..\build\app'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$files = (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs').FullName
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /langversion:5 /codepage:65001 /optimize+ /warnaserror+ /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll "/out:$out\PID-2350.exe" $files
if ($LASTEXITCODE) { throw 'PID-2350 build failed' }
