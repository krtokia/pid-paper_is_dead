#Requires -Version 7.4
param([switch]$VerifierOnly)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
Set-Location (Resolve-Path "$PSScriptRoot/../..")
$folder=New-Item -ItemType Directory -Force -Path 'build/setup-github'
$drive=New-Item -ItemType Directory -Force -Path "$folder/drive"
$pin=[IO.File]::ReadAllText("$PSScriptRoot/manifest.pub").Trim()
if ($pin -cnotmatch '\A[A-Za-z0-9+/]{500,600}={0,2}\z') {throw 'Invalid public key'}
$settings='internal static class Release { public const string Url="https://github.com/krtokia/pid-paper_is_dead/releases/", Pin="' + $pin + '"; }'
[IO.File]::WriteAllText("$folder/Release.g.cs",$settings)
$compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$options=@('/nologo','/platform:x64','/codepage:65001','/optimize+','/debug-','/warnaserror+','/define:GITHUB_RELEASE','/r:System.Windows.Forms.dll','/r:System.Drawing.dll')
$sources=@("$folder\Release.g.cs","$PSScriptRoot\Bootstrap.cs","$PSScriptRoot\GitHubRelease.cs")
& $compiler @options /target:exe /main:ReleaseTest "/out:$folder\ReleaseTest.exe" @sources tests\ReleaseTest.cs
if ($VerifierOnly) { return }
& $compiler @options /target:winexe "/out:$drive\Windows.exe" @sources
Copy-Item -LiteralPath "$PSScriptRoot/GitHub-README.txt" -Destination "$drive/README.txt"
$check=Start-Process -FilePath "$drive/Windows.exe" -ArgumentList '--check-config' -PassThru -Wait -WindowStyle Hidden
if ($check.ExitCode -ne 0) { throw 'Invalid GitHubRelease configuration' }
Get-FileHash "$drive/Windows.exe" | Format-List Path,Hash
