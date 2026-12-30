#Requires -Version 7.4
using namespace System.Security.Cryptography
param([switch]$Initialize)
$ErrorActionPreference='Stop'
$name='PID-2350.Manifest.v1'
$pinFile=Join-Path $PSScriptRoot 'manifest.pub'
if (![CngKey]::Exists($name)) {
    if (!$Initialize -or (Test-Path -LiteralPath $pinFile)) {
        throw 'Original signing key missing. Do not replace the pinned key.'
    }
    $settings=[CngKeyCreationParameters]::new()
    $settings.KeyUsage=[CngKeyUsages]::Signing
    $settings.ExportPolicy=[CngExportPolicies]::None
    $settings.Parameters.Add([CngProperty]::new('Length',[BitConverter]::GetBytes([int]3072),[CngPropertyOptions]::None))
    [CngKey]::Create([CngAlgorithm]::Rsa,$name,$settings).Dispose()
}
$key=[CngKey]::Open($name)
try {
    if ($key.IsMachineKey -or $key.ExportPolicy -ne [CngExportPolicies]::None -or
        $key.KeySize -ne 3072 -or $key.KeyUsage -ne [CngKeyUsages]::Signing) {throw 'Unexpected key policy'}
    $public=[Convert]::ToBase64String($key.Export([CngKeyBlobFormat]::GenericPublicBlob))
    if (!(Test-Path -LiteralPath $pinFile) -and $Initialize) {
        $stream=[IO.File]::Open($pinFile,[IO.FileMode]::CreateNew)
        try {$stream.Write([Text.Encoding]::ASCII.GetBytes($public))} finally {$stream.Dispose()}
    }
    if ([IO.File]::ReadAllText($pinFile).Trim() -cne $public) {throw 'Pinned key mismatch'}
} finally { $key.Dispose() }
Write-Host "Verified user CNG key. Public pin file SHA256 $((Get-FileHash $pinFile).Hash)"
