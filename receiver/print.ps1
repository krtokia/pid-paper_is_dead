param([ValidateSet('A','B','Receive')][string]$Job='Receive')
. "$PSScriptRoot/../tests/board.ps1"
if ($queue.DriverName -ne 'MS Publisher Color Printer') { throw 'Unverified driver' }
$id = [guid]::NewGuid().ToString('N')
$path = Join-Path $private ("spool-$id.ps")
$pdf = Join-Path $private ("PID-" + (Get-Date -Format yyyyMMdd-HHmmss) + "-" + $id.Substring(0,8) + ".pdf")
$start = [Diagnostics.ProcessStartInfo]::new($receiver)
$start.RedirectStandardInput = $start.RedirectStandardOutput = $true
$start.UseShellExecute = $false
$start.CreateNoWindow = $true
foreach ($arg in 'capture',$boardPort,$path,'manual') { $start.ArgumentList.Add($arg) }
$p = [Diagnostics.Process]::Start($start)
try {
    if ($p.StandardOutput.ReadLine() -ne 'READY') { throw 'Could not open receiver' }
    if ($Job -eq 'Receive') {
        Write-Host '수신 준비 완료. 90초 안에 PID-2350으로 문서 한 건을 인쇄하세요.'
    } else {
        & "$PSScriptRoot/../tests/fixture.ps1" -Job $Job
    }
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $done = $false
    while (!$p.HasExited -and $timer.Elapsed.TotalSeconds -lt 600) {
        Start-Sleep -Milliseconds 300
        if ($p.HasExited) { break }
        $stream = [IO.File]::Open("$path.part",'Open','Read','ReadWrite')
        try {
            $n = $stream.Length
            $null = $stream.Seek([Math]::Max([long]0,$n-512),'Begin')
            $buf = [byte[]]::new(512)
            $tail = [Text.Encoding]::ASCII.GetString($buf,0,$stream.Read($buf,0,512))
        } finally { $stream.Dispose() }
        if ($tail -match '%%EOF\r\n\x04\z' -and !(Get-PrintJob -PrinterName PID-2350)) {
            $done = $true
            break
        }
    }
    if (!$done) { throw 'Missing print boundary. Check queue and reconnect before retrying.' }
    $p.StandardInput.WriteLine()
    if (!$p.WaitForExit(6000) -or $p.ExitCode) { throw 'Capture failed' }
    Write-Host $p.StandardOutput.ReadToEnd()
    python receiver/convert.py $path $pdf | Out-Host
    Write-Host '보안상의 이유로 정상 출력되었습니다'
    $pdf
} finally {
    if (!$p.HasExited) { $p.StandardInput.Close(); $null = $p.WaitForExit(2000) }
    $p.Dispose()
    if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
}
