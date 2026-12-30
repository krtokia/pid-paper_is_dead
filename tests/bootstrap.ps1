#Requires -Version 7.4
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
Set-Location (Resolve-Path "$PSScriptRoot/..")
$settings='build\setup-preview\Release.g.cs'
$exe='build\setup-preview\drive\Windows.exe'
$fixture='cache\gs10081w64.exe'
if ((Get-FileHash -LiteralPath $fixture).Hash -ne 'E661BFBBBBBD3935A5B6F26DD5E5856E3B1434288178A1132BE1CDD5FC28ADB8') {throw 'Vendor test fixture unavailable'}
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /main:TrustTest /platform:x64 /codepage:65001 /optimize+ /debug- /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:build\setup-preview\TrustTest.exe $settings windows\setup\Bootstrap.cs windows\setup\TrustTest.cs
& .\build\setup-preview\TrustTest.exe (Resolve-Path $fixture).Path (Resolve-Path $exe).Path
$proc=Start-Process -FilePath $exe -ArgumentList '--check-config' -PassThru -WindowStyle Hidden -Wait
if ($proc.ExitCode -ne 10) {throw 'Preview unexpectedly configured'}
