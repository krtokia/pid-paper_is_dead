#Requires -Version 7.4
param([Parameter(Mandatory)][string]$Stage,[ValidateSet('A','B')][string]$Job='A')
. "$PSScriptRoot/board.ps1"
if ($queue.DriverName -ne 'MS Publisher Color Printer') {throw 'Unexpected driver'}
$dir=(Resolve-Path -LiteralPath $Stage).Path
if ((Split-Path $dir -Parent) -ne "$PWD\build" -or (Split-Path $dir -Leaf) -notmatch '^stage-[a-f0-9]{32}$') {throw 'Unknown staging directory'}
foreach ($entry in 'PID-2350.exe','pid-receiver.exe') {
    $ref=if($entry -eq 'PID-2350.exe') {'build/app/PID-2350.exe'} else {'build/clean-rust/release/pid-receiver.exe'}
    if ((Get-FileHash "$dir\$entry").Hash -ne (Get-FileHash $ref).Hash) { throw 'Staged binary mismatch' }
}
$p=Start-Process -FilePath "$dir\PID-2350.exe" -WorkingDirectory $dir -ArgumentList '--once' -WindowStyle Hidden -PassThru
$deadline = (Get-Date).AddSeconds(18)
do {
    Start-Sleep -Milliseconds 350
    if ($p.HasExited) { throw "App exited before print ($($p.ExitCode))" }
    $child=Get-CimInstance Win32_Process -Filter "ParentProcessId=$($p.Id) AND Name='pid-receiver.exe'"
} until ($child -or (Get-Date) -gt $deadline)
if (!$child -or $child.CommandLine -notmatch "capture $boardPort job\.ps manual") {throw 'Receiver not on expected port'}
$work=@(Get-ChildItem -LiteralPath $private -Directory -Filter 'work-*' | Where-Object { $_.CreationTime -ge $p.StartTime.AddSeconds(-1) -and (Test-Path -LiteralPath "$($_.FullName)\job.ps.part") })
if ($work.Count -ne 1 -or $work[0].Name -notmatch '^work-([a-f0-9]{32})$') { throw 'Not a single staged job' }
$id=$work[0].Name.Substring(5)
& "$PSScriptRoot/fixture.ps1" -Job $Job
if (!$p.WaitForExit(40000) -or $p.ExitCode -ne 0) {throw "Tray capture failed ($($p.ExitCode))"}
$pdf=@(Get-ChildItem -LiteralPath $private -Filter "PID-*-$id.pdf" -File)
if ($pdf.Count -ne 1) { throw 'Output file mismatch' }
qpdf --check $pdf[0].FullName
"Pages: $(qpdf --show-npages $pdf[0].FullName)"
$pdf[0].Name
