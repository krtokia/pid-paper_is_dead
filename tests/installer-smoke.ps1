#Requires -Version 7.4
param([Parameter(Mandatory)][string]$Stage)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
Set-Location (Resolve-Path "$PSScriptRoot/..")
$stageRoot=(Resolve-Path -LiteralPath $Stage).Path
if (Test-Path "$stageRoot/qpdf") {throw 'Refusing a stage with a preinstalled qpdf'}
$dir=(New-Item -ItemType Directory -Path "build/extract-$([guid]::NewGuid().ToString('N'))").FullName
& (Get-Command iscc.exe).Source /Q "/DStageDir=$stageRoot" "/DTestRoot=$dir" "/O$dir" tests\installer-smoke.iss
$p=Start-Process "$dir/TestExtract.exe" -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',"/LOG=""$dir\extract.log""" -WindowStyle Hidden -Wait -PassThru
if ($p.ExitCode) {throw "Test extraction failed ($($p.ExitCode)), see $dir\extract.log"}
$got="$dir/files/qpdf/qpdf-12.4.4-msvc64/bin/qpdf.exe"
if ((Get-FileHash $got).Hash -ne (Get-FileHash tools/qpdf/qpdf-12.4.4-msvc64/bin/qpdf.exe).Hash) {throw 'Unexpected qpdf'}
$check=Start-Process "$dir/files/PID-2350.exe" -ArgumentList '--self-test' -WindowStyle Hidden -Wait -PassThru
if ($check.ExitCode) {throw "Extracted runtime failed at step $($check.ExitCode)"}
"Upstream qpdf extraction and runtime self-test passed in $dir"
