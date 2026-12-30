#requires -Version 7.0
param([Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference = 'Stop'
$root = (Get-Item -LiteralPath "$PSScriptRoot/../..").FullName
$outDir = Get-Item -LiteralPath $Destination
if (!$outDir.PSIsContainer) { throw 'Expected an existing licenses directory.' }

function Copy-NoticeFile([string]$Source, [string]$Name) {
    $content = [IO.File]::ReadAllText($Source)
    if (!$content.Trim() -or $content -match '(?i)\b[a-z]:[\\/]|/(Users|home)/' -or
        $content.Contains($env:USERNAME, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Empty notice or possible local information in $Name"
    }
    Copy-Item -LiteralPath $Source -Destination (Join-Path $outDir.FullName $Name)
}

$metadata = cargo metadata --manifest-path "$root/receiver/Cargo.toml" --locked --offline --format-version 1 --filter-platform x86_64-pc-windows-msvc
if ($LASTEXITCODE) { throw 'Offline Cargo metadata failed.' }
$graph = $metadata | ConvertFrom-Json
$deps = $graph.packages | Where-Object id -ne $graph.resolve.root | Sort-Object name,version
if (!$deps) { throw 'Missing receiver dependencies.' }
$index = foreach ($dep in $deps) {
    $label = "$($dep.name)-$($dep.version)"
    $files = Get-ChildItem -LiteralPath (Split-Path $dep.manifest_path) -File |
        Where-Object Name -Match '^(licen[cs]e|notice|copying|copyright)([-_.]|$)'
    if (!$files) { throw "No local license found for $label" }
    foreach ($file in $files) {
        Copy-NoticeFile $file.FullName "rust-$label-$($file.Name)"
    }
    "$label  $($dep.license)"
}
Set-Content -LiteralPath (Join-Path $outDir.FullName 'rust-packages.txt') -Value $index -Encoding utf8

Copy-NoticeFile "$root/tools/gs/doc/src/thirdparty.rst" 'Ghostscript-thirdparty.rst.txt'
Copy-NoticeFile "$root/tools/qpdf/qpdf-12.4.4-msvc64/share/doc/qpdf/manual-html/_sources/acknowledgement.rst.txt" 'qpdf-acknowledgement.rst.txt'
# qpdf's own notice links to the standard license. Supply a local full text too.
$apache = Join-Path $outDir.FullName "rust-sha2-$(($deps | Where-Object name -eq 'sha2').version)-LICENSE-APACHE"
Copy-NoticeFile $apache 'Apache-2.0.txt'
