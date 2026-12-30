; Exercise the exact release files without registration, shortcuts or uninstaller.
[Setup]
AppName=PID-2350 package test
AppVersion=1.0
PrivilegesRequired=lowest
DefaultDirName={#TestRoot}\files
OutputBaseFilename=TestExtract
Uninstallable=no
UsePreviousAppDir=no
CreateAppDir=yes
CloseApplications=no
RestartApplications=no
SetupLogging=no
[Files]
Source: "{#StageDir}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
#include "..\windows\setup\qpdf.iss"
