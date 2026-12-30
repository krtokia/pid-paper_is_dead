#Requires -Version 7.4
param([string]$Url='', [string]$CertificateSha256='')
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
Set-Location (Resolve-Path "$PSScriptRoot/../..")
if ($Url -or $CertificateSha256) {
    if ($Url -cnotmatch '\Ahttps://[a-zA-Z0-9.-]+(:[0-9]+)?/([a-zA-Z0-9_.-]+/)*PID-2350-Setup\.exe\z' -or
        $CertificateSha256 -notmatch '\A[0-9a-f]{64}\z') { throw 'Provide a fixed HTTPS URL and the SHA256 of the DER code-signing certificate together' }
}
$mode = if ($Url) { 'configured' } else { 'preview' }
$folder = New-Item -ItemType Directory -Force -Path "build/setup-$mode"
$drive = New-Item -ItemType Directory -Force -Path "$folder/drive"
$settings = 'internal static class Release { public static readonly string Url="' + $Url + '", Pin="' + $CertificateSha256 + '"; }'
[IO.File]::WriteAllText("$folder/Release.g.cs",$settings)
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $compiler /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ /debug- /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$drive\Windows.exe" "$folder\Release.g.cs" windows\setup\Bootstrap.cs
Copy-Item -LiteralPath windows/setup/README.txt -Destination "$drive/README.txt"
$check=Start-Process -FilePath "$drive/Windows.exe" -ArgumentList '--check-config' -PassThru -Wait -WindowStyle Hidden
if ($check.ExitCode -ne $(if ($Url) {0} else {10})) { throw 'Bootstrap mode mismatch' }
Get-ChildItem -LiteralPath $drive | Select-Object Name,Length
