#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Destination,
    [Parameter(Mandatory)][ValidatePattern('\A[0-9]+\.[0-9]+\.[0-9]+\z')][string]$Version
)
$ErrorActionPreference = 'Stop'
$root = (Get-Item -LiteralPath "$PSScriptRoot/../..").FullName
$outDir = Get-Item -LiteralPath $Destination
if (!$outDir.PSIsContainer) { throw 'Expected an existing licenses directory.' }
$gs = "$root/tools/gs"
foreach ($binary in 'gswin64c.exe','gsdll64.dll') {
    if ((Get-Item -LiteralPath "$gs/bin/$binary").VersionInfo.FileVersion -ne '10.08.1') {
        throw "Review notices for changed $binary"
    }
}
$archive = 'ghostscript-10.08.1.tar.xz'
$url = "https://github.com/ArtifexSoftware/ghostpdl-downloads/releases/download/gs10081/$archive"
$sha = 'd0fd005b1c4bdefdc7f4810c944854475579cd0d64dfdb4aca45203d8744eca8'
$cache = "$root/cache/$archive"
[IO.Directory]::CreateDirectory("$root/cache") | Out-Null
if (!(Test-Path -LiteralPath $cache)) {
    Invoke-WebRequest -Uri $url -OutFile $cache
}
if ((Get-FileHash -LiteralPath $cache -Algorithm SHA256).Hash -ne $sha) {
    throw "Invalid Ghostscript source SHA256. Check cache/$archive before retrying."
}

function Write-Notice([string]$Name, [string]$Content) {
    if (!$Content.Trim() -or $Content -match '\x00|\b[a-z]:[\\/]|/(Users|home)/' -or
        ($env:USERNAME -and $Content.Contains($env:USERNAME, [StringComparison]::OrdinalIgnoreCase))) {
        throw "Invalid text or possible local information in $Name"
    }
    [IO.File]::WriteAllText((Join-Path $outDir.FullName $Name), $Content)
}

$files = @(
    'LICENSE','DroidSansFallback.NOTICE','brotli/LICENSE','cups/LICENSE.txt',
    'extract/COPYING','freetype/LICENSE.TXT','freetype/docs/FTL.TXT',
    'freetype/src/bdf/README','freetype/src/pcf/README',
    'freetype/src/autofit/ft-hb-ft.c','freetype/src/autofit/ft-hb-decls.h',
    'freetype/src/autofit/ft-hb-types.h',
    'jbig2dec/LICENSE','jbig2dec/COPYING','jpeg/README','lcms2mt/COPYING',
    'leptonica/leptonica-license.txt','libpng/LICENSE','openjpeg/LICENSE',
    'tesseract/LICENSE','tiff/LICENSE.md','zlib/LICENSE'
)
$temp = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
try {
    $members = $files | ForEach-Object { "ghostscript-10.08.1/$_" }
    tar.exe -xf $cache -C $temp @members
    if ($LASTEXITCODE) { throw 'Cannot read Ghostscript source notices.' }
    foreach ($file in $files) {
        $content = [IO.File]::ReadAllText("$temp/ghostscript-10.08.1/$file")
        if ($file -like 'freetype/src/autofit/*') {
            $content = [regex]::Match($content, '(?s)/\*(?:(?!\*/).)*?Copyright.*?\*/').Value
        }
        $label = $file.Replace('/','-') -replace '\.txt$',''
        Write-Notice "Ghostscript-$label.txt" $content
    }
} finally {
    if ((Resolve-Path -LiteralPath $temp).Path -eq $temp) { Remove-Item -LiteralPath $temp -Recurse -Force }
}

$maps = foreach ($map in Get-ChildItem -LiteralPath "$gs/Resource/CMap" -File | Sort-Object Name) {
    if ($map.Name -eq 'Identity-UTF16-H') { continue }
    $lines = [IO.File]::ReadAllLines($map.FullName) -match '^%%Copyright'
    if (!$lines) { throw "Missing copyright for $($map.Name)" }
    $map.Name
    $lines
}
Write-Notice 'Ghostscript-CMaps.txt' ($maps -join "`n")
$fonts = foreach ($font in Get-ChildItem -LiteralPath "$gs/Resource/Font" -File | Sort-Object Name) {
    $font.Name
    Get-Content -LiteralPath $font.FullName -TotalCount 10 | Where-Object { $_ -match '^%.*Copyright|^/Notice' }
}
Write-Notice 'Ghostscript-fonts.txt' ($fonts -join "`n")
Write-Notice 'Sources.txt' @"
PID-2350 v$Version (AGPL-3.0-only)
https://github.com/krtokia/pid-paper_is_dead/tree/v$Version

Ghostscript 10.08.1 by Artifex Software, Inc. (AGPL-3.0-or-later)
gswin64c.exe, gsdll64.dll, lib, Resource and iccprofiles
$url
SHA256 $sha
See Ghostscript-LICENSE.txt for font exceptions and CMap terms.
Droid Sans Fallback is credited in Ghostscript-DroidSansFallback.NOTICE.txt.
This software is based in part on the work of the Independent JPEG Group.
Portions of this software are copyright (C) 2026 The FreeType Project
(www.freetype.org). All rights reserved.
Additional upstream notices include optional components.

serialport 4.10.1 by the serialport-rs contributors (MPL-2.0)
https://static.crates.io/crates/serialport/serialport-4.10.1.crate
SHA256 6ba5f8f29aa20853c4e3e85a33ec580eb66be1f057142e77a333834a318bacf2

qpdf 12.4.4 (separate download during installation)
https://github.com/qpdf/qpdf/releases/tag/v12.4.4
"@
