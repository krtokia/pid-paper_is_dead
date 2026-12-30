#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
$out = Join-Path $PSScriptRoot '..\build\notice-test'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$exe = Join-Path $out 'NoticeTest.exe'
$notice = Join-Path $PSScriptRoot '..\windows\app\PrintNotice.cs'
$test = Join-Path $PSScriptRoot 'NoticeTest.cs'
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /platform:x64 /langversion:5 /codepage:65001 /optimize+ /warnaserror+ /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$exe" $notice $test
if ($LASTEXITCODE) { throw 'Notice test build failed' }
& $exe
if ($LASTEXITCODE) { throw 'Notice test failed' }
