$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location (Split-Path $PSScriptRoot)
$queue = Get-Printer -Name PID-2350
if ($queue.PortName -notmatch '^USB\d+$' -or $queue.Shared -or
    $queue.DriverName -notin 'Microsoft PS Class Driver','MS Publisher Color Printer') { throw 'Unexpected printer' }
$usb = Get-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Control\Print\Monitors\USB Monitor\Ports\$($queue.PortName)"
$devices = @(Get-PnpDevice -PresentOnly | Where-Object InstanceId -Match '^USB\\VID_CAFE&PID_4019(&MI_0[02])?\\|^USBPRINT\\PAPER_IS_DEADPID-2350\\')
$serial = @($devices | Where-Object Class -eq Ports)
$printer = @($devices | Where-Object InstanceId -like 'USBPRINT\*')
if ($devices.Count -ne 4 -or $serial.Count -ne 1 -or $printer.Count -ne 1 -or ($devices.Status -ne 'OK') -or
    $usb.'Device Id' -notin $devices.InstanceId -or $usb.'Device Id' -notmatch 'VID_CAFE&PID_4019&MI_02' -or
    (Get-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Enum\$($printer[0].InstanceId)\Device Parameters").PortName -ne $queue.PortName) {
    throw 'PID-2350 interface or port mismatch'
}
$boardPort = (Get-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Enum\$($serial[0].InstanceId)\Device Parameters").PortName
if ($boardPort -notmatch '^COM[0-9]+$' -or (Get-PrintJob -PrinterName PID-2350)) { throw 'Check serial port or unfinished print jobs' }
Write-Host "PID-2350 $($queue.DriverName) $($queue.PortName) $boardPort"
$receiver = (Resolve-Path 'receiver/target/release/pid-receiver.exe').Path
$private = Join-Path $env:LOCALAPPDATA 'PID-2350'
if (!(Test-Path -LiteralPath $private)) {
    $acl = [Security.AccessControl.DirectorySecurity]::new()
    $acl.SetAccessRuleProtection($true,$false)
    $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new([Security.Principal.WindowsIdentity]::GetCurrent().User,'FullControl','ContainerInherit,ObjectInherit','None','Allow'))
    [IO.FileSystemAclExtensions]::CreateDirectory($acl,$private) | Out-Null
}
if ((Get-Item -LiteralPath $private).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Unexpected output path' }
$access = Get-Acl -LiteralPath $private
$rules = $access.GetAccessRules($true,$true,[Security.Principal.SecurityIdentifier])
if (!$access.AreAccessRulesProtected -or $rules.Count -ne 1 -or
    $rules[0].IdentityReference -ne [Security.Principal.WindowsIdentity]::GetCurrent().User) {
    throw 'Expected a private PID-2350 output directory'
}
