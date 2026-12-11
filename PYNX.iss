[Setup]
AppName=PYNX ERP
AppVersion=1.0
DefaultDirName={localappdata}\Programs\PYNX
DefaultGroupName=PYNX ERP
PrivilegesRequired=lowest
OutputDir=Installer
OutputBaseFilename=PYNX-Setup
Compression=lzma
SolidCompression=yes
[Files]
Source: "Pynx\bin\Release\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{group}\PYNX ERP"; Filename: "{app}\Pynx.exe"
Name: "{userdesktop}\PYNX ERP"; Filename: "{app}\Pynx.exe"
[Run]
Filename: "{app}\Pynx.exe"; Parameters: "--initialize-db"; StatusMsg: "Initializing PYNX database..."; Flags: waituntilterminated
Filename: "{app}\Pynx.exe"; Description: "Launch PYNX ERP"; Flags: postinstall nowait skipifsilent
[Code]
function InitializeSetup(): Boolean;
var Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) and (Release >= 528040);
  if not Result then MsgBox('PYNX requires .NET Framework 4.8 or later. Install it before running setup.', mbError, MB_OK);
end;
