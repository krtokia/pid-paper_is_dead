param([switch]$Probe)
. "$PSScriptRoot/board.ps1"
$extra = @()
if ($Probe) { $extra += '--probe' }
python tests/roundtrip.py $receiver $boardPort $private @extra
