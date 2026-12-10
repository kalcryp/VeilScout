#define MyAppName "VeilScout"
#define MyAppPublisher "VeilScout"
#define MyAppExeName "VeilScout.exe"
#define MyAppId "{{6D7ED979-FC39-4D6A-83A4-6493E2C61A16}}"

#ifndef MyAppVersion
  #define MyAppVersion "0.0.0"
#endif

#ifndef MyAppVersionInfo
  #define MyAppVersionInfo "0.0.0.0"
#endif

[Setup]
AppId={#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL=https://github.com/kalcryp/VeilScout
DefaultDirName={autopf}\VeilScout
DefaultGroupName={#MyAppName}
UsePreviousAppDir=yes
DisableDirPage=no
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
Compression=lzma
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
CloseApplicationsFilter={#MyAppExeName},StatisticsAnalysisTool.exe
RestartApplications=no
OutputDir=..\..
OutputBaseFilename=VeilScout-v{#MyAppVersion}-windows-x64
SetupIconFile=..\..\src\VeilScout\sat-icon.ico
VersionInfoVersion={#MyAppVersionInfo}
VersionInfoProductVersion={#MyAppVersionInfo}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Dirs]
Name: "{app}"; Permissions: users-modify
Name: "{app}\UserData"; Permissions: users-modify; Flags: uninsneveruninstall

[InstallDelete]
; Limpia binarios y accesos directos de la versión anterior (StatisticsAnalysisTool)
; para que el relanzado del updater no vuelva a abrir el ejecutable antiguo.
Type: files; Name: "{app}\StatisticsAnalysisTool.exe"
Type: files; Name: "{app}\StatisticsAnalysisTool.pdb"
Type: files; Name: "{app}\StatisticsAnalysisTool.dll"
Type: files; Name: "{app}\StatisticsAnalysisTool.deps.json"
Type: files; Name: "{app}\StatisticsAnalysisTool.runtimeconfig.json"
Type: files; Name: "{app}\StatisticsAnalysisTool.dll.config"
Type: filesandordirs; Name: "{autoprograms}\Statistics Analysis Tool"
Type: files; Name: "{autodesktop}\Statistics Analysis Tool.lnk"

[Files]
Source: "..\..\src\VeilScout\bin\Release\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Run]
; Se lanza el ejecutable nuevo al terminar, también en modo silencioso (auto-update).
Filename: "{app}\{#MyAppExeName}"; Flags: nowait runascurrentuser

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\{#MyAppExeName}"
Name: "{group}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\{#MyAppExeName}"; Tasks: desktopicon
