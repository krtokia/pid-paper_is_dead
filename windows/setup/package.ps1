#Requires -Version 7.4
param([ValidatePattern('\A[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z')][string]$Candidate)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference=$true
Set-Location (Resolve-Path "$PSScriptRoot/../..")
# Keep user directories out of Rust panic strings, including embedded dependency paths.
$env:CARGO_ENCODED_RUSTFLAGS=("--remap-path-prefix=$env:USERPROFILE=/profile","--remap-path-prefix=$PWD=/project","-Cstrip=symbols") -join [char]31
mise exec -- cargo build --manifest-path receiver/Cargo.toml --target-dir build/clean-rust --release --locked --offline
if ($LASTEXITCODE -ne 0) { throw 'Receiver build failed' }
& .\windows\app\build.ps1
$compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $compiler /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ /debug- /r:System.Windows.Forms.dll /out:build\app\Register.exe windows\setup\Register.cs
$stage = (New-Item -ItemType Directory -Path ("build/stage-" + [guid]::NewGuid().ToString('N'))).FullName
New-Item -ItemType Directory -Path "$stage\gs\bin","$stage\licenses" | Out-Null
Copy-Item -LiteralPath build/app/PID-2350.exe,build/app/Register.exe,build/clean-rust/release/pid-receiver.exe -Destination $stage
if ($Candidate) {
    Copy-Item windows/setup/Candidate.txt -Destination $stage
    Copy-Item LICENSE -Destination "$stage/licenses/PID-2350-AGPL.txt"
    & "$PSScriptRoot/github-notices.ps1" -Destination "$stage/licenses" -Version $Candidate
    & "$PSScriptRoot/notices.ps1" -Destination "$stage/licenses"
} else {
    Copy-Item windows/setup/Preview.txt -Destination $stage
}
Copy-Item -LiteralPath tools/gs/bin/gswin64c.exe,tools/gs/bin/gsdll64.dll -Destination "$stage\gs\bin"
Copy-Item -LiteralPath tools/gs/Resource,tools/gs/iccprofiles,tools/gs/lib -Recurse -Destination "$stage\gs"
Copy-Item -LiteralPath tools/gs/doc/COPYING -Destination "$stage\licenses\Ghostscript-AGPL.txt"
$qpdf='tools/qpdf/qpdf-12.4.4-msvc64'
if (!$Candidate) {
    New-Item -ItemType Directory -Path "$stage/qpdf/bin" | Out-Null
    Copy-Item -LiteralPath "$qpdf/bin/qpdf.exe" -Destination "$stage\qpdf\bin"
    Get-ChildItem "$qpdf/bin" -File -Filter '*.dll' | Copy-Item -Destination "$stage\qpdf\bin"
}
Copy-Item -LiteralPath "$qpdf/share/doc/qpdf/manual-html/_sources/license.rst.txt" -Destination "$stage\licenses\qpdf.txt"
foreach ($file in Get-ChildItem -LiteralPath $stage -File -Filter '*.exe') {
    $bytes=[IO.File]::ReadAllBytes($file.FullName)
    foreach ($encoding in [Text.Encoding]::UTF8,[Text.Encoding]::Unicode) {
        $text=$encoding.GetString($bytes)
        if ($text.Contains($env:USERNAME) -or $text.Contains($PWD.Path) -or $text.Contains($env:USERPROFILE)) {
            throw "Local identifier in $($file.Name)"
        }
    }
}
if ($Candidate) {
    & "$PWD/tests/installer-smoke.ps1" -Stage $stage
} else {
    $check=Start-Process -FilePath "$stage\PID-2350.exe" -ArgumentList '--self-test' -WindowStyle Hidden -Wait -PassThru
    if ($check.ExitCode -ne 0) {throw "App self-test failed at step $($check.ExitCode)"}
}
"Staged runtime verified at $stage"
if ($Candidate) {
    $dest="build/installer/$Candidate"
    New-Item -ItemType Directory -Force -Path $dest | Out-Null
    & (Get-Command iscc.exe).Source /Q "/DStageDir=$stage" "/DCandidate=$Candidate" "/O$PWD\build\installer\$Candidate" windows\setup\PID-2350.iss
    Get-FileHash "$dest/PID-2350-Setup.exe" | Format-List Hash,Path
} else {
    & (Get-Command iscc.exe).Source /Qp "/DStageDir=$stage" windows\setup\PID-2350.iss
    Get-FileHash build/installer/PID-2350-Setup-Preview.exe | Format-List Hash,Path
}
