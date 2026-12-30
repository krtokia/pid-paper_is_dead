[Setup]
#ifdef Candidate
AppId=PaperIsDead.PID2350
AppName=PID-2350
AppVersion={#Candidate}
AppPublisher=Paper Is Dead
AppVerName=PID-2350 {#Candidate}
DefaultDirName={localappdata}\Programs\PID-2350
DefaultGroupName=PID-2350
OutputBaseFilename=PID-2350-Setup
InfoBeforeFile=Candidate.txt
#else
AppId=PaperIsDead.PID2350.Preview
AppName=PID-2350 (Local Preview)
AppVersion=0.1.0
AppPublisher=Paper Is Dead
AppVerName=PID-2350 0.1.0 (Local Preview)
DefaultDirName={localappdata}\Programs\PID-2350-Preview
DefaultGroupName=PID-2350
OutputDir=..\..\build\installer
OutputBaseFilename=PID-2350-Setup-Preview
InfoBeforeFile=Preview.txt
#endif
UninstallDisplayIcon={app}\PID-2350.exe
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
DisableProgramGroupPage=yes
SetupLogging=no

[Languages]
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: startup; Description: "로그인 시 PID-2350 수신기 실행 / Start receiver at sign-in"; Flags: unchecked

[Files]
Source: "{#StageDir}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
#ifdef Candidate
#include "qpdf.iss"
#endif

[Icons]
Name: "{group}\PID-2350"; Filename: "{app}\PID-2350.exe"
Name: "{group}\PID-2350 - Printer Setup"; Filename: "{app}\Register.exe"
Name: "{group}\Uninstall PID-2350"; Filename: "{uninstallexe}"
#ifdef Candidate
Name: "{userstartup}\PID-2350"; Filename: "{app}\PID-2350.exe"; Tasks: startup
#else
Name: "{userstartup}\PID-2350 Preview"; Filename: "{app}\PID-2350.exe"; Tasks: startup
#endif

[Run]
Filename: "{app}\Register.exe"; Description: "연결된 프린터 확인 및 등록 / Printer setup"; Flags: postinstall skipifsilent waituntilterminated
Filename: "{app}\PID-2350.exe"; Description: "수신기 시작 / Launch receiver"; Flags: postinstall skipifsilent nowait
