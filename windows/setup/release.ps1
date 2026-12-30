#Requires -Version 7.4
using namespace System.Security.Cryptography
param(
    [Parameter(Mandatory,Position=0)]
    [ValidatePattern('\A(0|[1-9][0-9]{0,3})\.(0|[1-9][0-9]{0,3})\.(0|[1-9][0-9]{0,3})\z')]
    [string]$Version,
    [switch]$Publish
)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
Set-Location (Resolve-Path "$PSScriptRoot/../..")
& "$PSScriptRoot/signing.ps1"
$tag="v$Version"
$exe='PID-2350-Setup.exe'
if ($Publish) {
    $commit=git rev-parse HEAD
    & "$PSScriptRoot/publish.ps1" -Version $Version -Commit $commit -Preflight
    mise run check
}
& "$PSScriptRoot/package.ps1" -Candidate $Version
& "$PSScriptRoot/github-build.ps1"
& "$PSScriptRoot/drive.ps1" -Mode github
$temp=New-Item -ItemType Directory -Path "build/releases/$tag/$([guid]::NewGuid().ToString('N'))"
$copy=Join-Path $temp.FullName $exe
[IO.File]::Copy("$PWD/build/installer/$Version/$exe",$copy)
$hash=(Get-FileHash -LiteralPath $copy).Hash
$size=(Get-Item -LiteralPath $copy).Length
if ($size -lt 1 -or $size -gt 256MB) {throw 'Invalid staged file'}
$issued=[DateTimeOffset]::UtcNow
$manifest=[ordered]@{
    product='PID-2350'
    version=$Version
    issued=$issued.ToUnixTimeSeconds()
    expires=$issued.AddDays(180).ToUnixTimeSeconds()
    size=$size
    sha256=$hash
    path="download/$tag/$exe"
} | ConvertTo-Json -Compress
$raw=[Text.Encoding]::UTF8.GetBytes($manifest)
$key=[CngKey]::Open('PID-2350.Manifest.v1')
$rsa=[RSACng]::new($key)
try {
    $proof=$rsa.SignData($raw,[HashAlgorithmName]::SHA256,[RSASignaturePadding]::Pkcs1)
} finally {
    $rsa.Dispose()
    $key.Dispose()
}
[IO.File]::WriteAllBytes("$temp/manifest.json",$raw)
[IO.File]::WriteAllBytes("$temp/manifest.sig",$proof)
& ./build/setup-github/ReleaseTest.exe $temp.FullName
mise exec -- python tests/release_http.py $temp.FullName
Write-Host "Verified release at $temp"
if ($Publish) {
    & "$PSScriptRoot/publish.ps1" -Version $Version -Commit $commit -Directory $temp.FullName
}
