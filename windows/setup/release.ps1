#Requires -Version 7.4
using namespace System.Security.Cryptography
param(
    [Parameter(Mandatory,Position=0)][ValidatePattern('\A[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z')][string]$Version,
    [switch]$Renew,
    [ValidatePattern('\A[0-9A-Fa-f]{64}\z')][string]$BuiltSha256
)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
Set-Location (Resolve-Path "$PSScriptRoot/../..")
& "$PSScriptRoot/signing.ps1"
$relative="windows/$Version/PID-2350-Setup.exe"
$target="$PWD/build/r2-candidates/$Version/pid-2350"
if ($Renew -and $BuiltSha256) {throw 'Choose one input'}
if ($Renew) {
    $source="$target/$relative"
    $old=[IO.File]::ReadAllBytes("$target/manifest.json")
    $proof=[IO.File]::ReadAllBytes("$target/manifest.sig")
    $pub=[Convert]::FromBase64String([IO.File]::ReadAllText("$PSScriptRoot/manifest.pub"))
    $publicKey=[CngKey]::Import($pub,[CngKeyBlobFormat]::GenericPublicBlob)
    $verifier=[RSACng]::new($publicKey)
    try {
        if (!$verifier.VerifyData($old,$proof,[HashAlgorithmName]::SHA256,[RSASignaturePadding]::Pkcs1)) {
            throw 'Cannot renew untrusted release'
        }
    } finally {$verifier.Dispose(); $publicKey.Dispose()}
    $prior=[Text.Encoding]::UTF8.GetString($old) | ConvertFrom-Json
    if ($prior.path -cne $relative -or $prior.version -cne $Version) {throw 'Cannot renew another version'}
    $BuiltSha256=$prior.sha256
    $target="$PWD/build/r2-candidates/$Version-renew-$([DateTime]::UtcNow.ToString('yyyyMMddHHmmss'))/pid-2350"
} else {
    if (Test-Path -LiteralPath $target) {throw 'Already signed. Increment the version or use -Renew.'}
    if (!$BuiltSha256) { & "$PSScriptRoot/package.ps1" -Candidate $Version }
    $source="$PWD/build/installer/$Version/PID-2350-Setup.exe"
}
if (!$Renew -and !$BuiltSha256) { $BuiltSha256=(Get-FileHash -LiteralPath $source).Hash }
if ((Get-FileHash -LiteralPath $source).Hash -ne $BuiltSha256) {throw 'Input hash mismatch'}
& "$PSScriptRoot/r2-build.ps1" -VerifierOnly
# Sign and verify in a fresh staging tree before exposing any upload folder.
$temp=New-Item -ItemType Directory -Path "$PWD/build/r2-stage-$([guid]::NewGuid().ToString('N'))"
$copy="$temp/$relative"
New-Item -ItemType Directory -Path (Split-Path $copy) | Out-Null
[IO.File]::Copy($source,$copy)
$hash=(Get-FileHash -LiteralPath $copy).Hash
$size=(Get-Item -LiteralPath $copy).Length
if ($hash -ne $BuiltSha256 -or $size -lt 1 -or $size -gt 256MB) {throw 'Invalid staged file'}
$issued=[DateTimeOffset]::UtcNow
$manifest=[ordered]@{
    product='PID-2350'
    version=$Version
    issued=$issued.ToUnixTimeSeconds()
    expires=$issued.AddDays(180).ToUnixTimeSeconds()
    size=$size
    sha256=$hash
    path=$relative
} | ConvertTo-Json -Compress
$raw=[Text.Encoding]::UTF8.GetBytes($manifest)
$key=[CngKey]::Open('PID-2350.Manifest.v1')
$rsa=[RSACng]::new($key)
try {
    $proof=$rsa.SignData($raw,[HashAlgorithmName]::SHA256,[RSASignaturePadding]::Pkcs1)
} finally {$rsa.Dispose(); $key.Dispose()}
[IO.File]::WriteAllBytes("$temp/manifest.json",$raw)
[IO.File]::WriteAllBytes("$temp/manifest.sig",$proof)
& ./build/setup-r2/R2Test.exe $temp.FullName
mise exec -- python tests/r2_http.py $temp.FullName
$parent=New-Item -ItemType Directory -Force -Path (Split-Path $target)
$root=[IO.Path]::GetFullPath("$PWD/build/")
$destination=[IO.Path]::GetFullPath($target)
if (!$temp.FullName.StartsWith($root) -or !$destination.StartsWith($root+'r2-candidates\')) {throw 'Unexpected staging path'}
[IO.Directory]::Move($temp.FullName,$destination)
Write-Host "Local candidate only: $destination"
Write-Host "Manifest expires UTC $($issued.AddDays(180).ToString('u')). Review third-party distribution terms before publication."
