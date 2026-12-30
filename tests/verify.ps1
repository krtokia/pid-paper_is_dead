#Requires -Version 7.4
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location (Split-Path $PSScriptRoot)
New-Item -ItemType Directory -Force -Path build | Out-Null

# Only synthetic data, no ports or disks connected to a board.
gswin64c -q -dSAFER -dBATCH -dNOPAUSE -sDEVICE=pdfwrite '-sOutputFile=build/smoke.pdf' -c '/Helvetica findfont 24 scalefont setfont 72 720 moveto (Paper Is Dead) show showpage'
qpdf --check build/smoke.pdf
if ((qpdf --show-npages build/smoke.pdf) -ne '1') { throw 'PDF page count mismatch' }

Push-Location tests/rust-smoke
try {
    cargo fmt --check
    cargo clippy --offline -- -D warnings
    cargo test --offline
    if ((cargo run --offline --quiet) -ne 'Hello, world!') { throw 'Unexpected output from MSVC binary' }
    Write-Output 'Rust MSVC build and run OK'
} finally { Pop-Location }

Push-Location receiver
try {
    cargo fmt --check
    cargo clippy --locked --offline --all-targets -- -D warnings
    cargo test --locked --offline
    cargo build --locked --offline --release
} finally { Pop-Location }
python -m unittest discover -s tests -p test_conversion.py

$out = 'build/usb-printer'
cmake -S firmware -B $out -G Ninja -DPICO_BOARD=waveshare_rp2350_usb_a `
    "-Dpicotool_DIR=$PWD/tools/picotool/picotool" "-Dpioasm_DIR=$PWD/tools/pico/pioasm" `
    "-DPICO_SDK_PATH=$PWD/sdk/pico-sdk" "-DPICO_TINYUSB_PATH=$PWD/sdk/tinyusb"
cmake --build $out --parallel 6
foreach ($ext in 'elf','uf2') {
    $artifact = Get-Item "$out/usb_printer.$ext"
    if ($artifact.Length -eq 0) { throw "Empty $ext output" }
    Get-FileHash $artifact.FullName | Format-List Path,Hash
}
$info = picotool info -a "$out/usb_printer.uf2" | Out-String
if ($info -notmatch 'pico_board:\s+waveshare_rp2350_usb_a\b' -or $info -notmatch 'target chip:\s+RP2350\b') {
    throw 'Wrong UF2 target'
}
$symbols = arm-none-eabi-nm "$out/usb_printer.elf" | Out-String
if ($symbols -notmatch '\btud_printer_n_read\b' -or $symbols -notmatch '\btud_cdc_n_write\b') {
    throw 'Printer or CDC symbols missing'
}
python tests/check_name.py
Write-Output 'Waveshare RP2350-USB-A UF2 and Printer + CDC ELF checks passed'
