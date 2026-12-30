#Requires -Version 7.4
# Build an image only. Never write to USB or change Windows settings here.
param([ValidateSet('preview','configured','github')][string]$Mode='preview')
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
Set-Location (Resolve-Path "$PSScriptRoot/../..")
$dir="$PWD/build/setup-$Mode/drive"
$exe="$dir/Windows.exe"
if (!(Test-Path -LiteralPath $exe -PathType Leaf)) {throw 'Run windows/setup/build.ps1 first'}
if ($Mode -eq 'configured') {
    if ((Get-AuthenticodeSignature -LiteralPath $exe).Status -ne 'Valid') { throw 'Sign Windows.exe before building the configured image' }
}
$dest=if ($Mode -eq 'preview') {'build/msc'} else {"build/msc-$Mode"}
mise exec -- cmake -S firmware -B $dest -G Ninja -DPICO_BOARD=waveshare_rp2350_usb_a `
    "-Dpicotool_DIR=$PWD/tools/picotool/picotool" "-Dpioasm_DIR=$PWD/tools/pico/pioasm" `
    "-DPICO_SDK_PATH=$PWD/sdk/pico-sdk" "-DPICO_TINYUSB_PATH=$PWD/sdk/tinyusb" "-DPID_SETUP_DIR=$dir"
mise exec -- cmake --build $dest --parallel 5
mise exec -- python tests/msc_check.py $dest $dir
mise exec -- picotool info -a "$dest/usb_printer.uf2"
Get-FileHash "$dest/usb_printer.uf2" | Format-List Hash,Path
