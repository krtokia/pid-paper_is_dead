using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

internal static class Register
{
    // All inputs are fixed or locally enumerated. No user-supplied PowerShell.
    const string Check = @"
$ErrorActionPreference='Stop'
$name='PID-2350'
$driver='MS Publisher Color Printer'
Import-Module (Join-Path $PSHOME 'Modules\PrintManagement\PrintManagement.psd1')
$ids=@(Get-CimInstance Win32_PnPEntity -Filter 'Present=True' | Where-Object Status -eq OK | Select-Object -ExpandProperty DeviceID)
$print=@($ids | Where-Object {$_ -like 'USBPRINT\PAPER_IS_DEADPID-2350\*'})
$iface=@($ids | Where-Object {$_ -like 'USB\VID_CAFE&PID_4019&MI_02\*'})
$serial=@($ids | Where-Object {$_ -like 'USB\VID_CAFE&PID_4019&MI_00\*'})
if ($print.Count -ne 1 -or $iface.Count -ne 1 -or $serial.Count -ne 1) {exit 2}
$root='HKLM:\SYSTEM\CurrentControlSet\'
$port=(Get-ItemProperty -LiteralPath ($root+'Enum\'+$print[0]+'\Device Parameters')).PortName
if ($port -notmatch '^USB[0-9]+$') {exit 2}
$monitor=Get-ItemProperty -LiteralPath ($root+'Control\Print\Monitors\USB Monitor\Ports\'+$port)
if ($monitor.'Device Id' -ne $iface[0]) {exit 2}
$queues=@(Get-Printer)
$old=$queues | Where-Object Name -eq $name
if ($old) {
 if ($old.Shared -or $old.PortName -ne $port -or $old.DriverName -ne $driver) {exit 3}
 exit 0
}
if ($queues | Where-Object PortName -eq $port) {exit 3}
";
    const string Add = @"
if (!(Get-PrinterDriver | Where-Object Name -eq $driver)) {Add-PrinterDriver -Name $driver}
Add-Printer -Name $name -PortName $port -DriverName $driver
Set-PrintConfiguration -PrinterName $name -Color $true
";
    [STAThread]
    public static int Main(string[] args) {
        bool check=args.Length==1 && args[0]=="--check";
        if (!check && args.Length!=0) return 11;
        if (!check && MessageBox.Show("연결된 PID-2350을 확인하고 프린터 목록에 추가할까요?\nWindows 기본 제공 MS Publisher Color Printer 드라이버를 사용합니다.\n이미 등록된 다른 프린터는 변경하지 않습니다.",
            "PID-2350",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes) return 12;
        string exe=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        int result=1;
        try {
            var command=(Check+(check?"exit 4":Add)).Replace("\r","");
            using (var child=Process.Start(new ProcessStartInfo(exe,"-NoProfile -NonInteractive -Command \""+command+"\"") {
                UseShellExecute=false, CreateNoWindow=true, WorkingDirectory=Environment.SystemDirectory
            })) {
                if (!child.WaitForExit(90000)) { child.Kill(); return 5; }
                result=child.ExitCode;
            }
        } catch (Exception) { result=1; }
        if (!check) {
            string message=result==0?"PID-2350 프린터를 사용할 수 있습니다.":
                result==2?"보드 한 대를 USB-C로 연결하고 잠시 후 다시 실행하세요.":
                result==3?"이름 또는 포트가 다른 프린터와 충돌합니다. 기존 설정을 유지합니다.":
                "설정을 마치지 못했습니다. Windows에서 드라이버 설치 권한을 확인하고 프린터 등록을 다시 실행하세요.";
            MessageBox.Show(message,"PID-2350");
        }
        return result;
    }
}
