; Chinese AI ATC Pro — single Windows installer definition.
; Built with Inno Setup 6 (ISCC.exe) on Windows; see installer/build-installer.ps1.
; The installer passes MSFS 2024 detection and environment detection scripts and reports
; results; no actual Windows/MSFS verification can be performed on the development host.

#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif

[Setup]
AppId={{B7B2E4A1-6C9D-4C3B-9E1D-5F2A7C8D9E01}
AppName=Chinese AI ATC Pro
AppVersion={#AppVersion}
AppPublisher=Chinese AI ATC Pro
DefaultDirName={localappdata}\Programs\Chinese AI ATC Pro
DefaultGroupName=Chinese AI ATC Pro
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=Chinese-AI-ATC-Pro-Setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
UninstallDisplayName=Chinese AI ATC Pro
SetupLogging=yes
CloseApplications=yes
CloseApplicationsFilter=ChineseAiAtc.Host.exe

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Default.isl"

[Files]
Source: "..\dist\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\tools\detect-environment.ps1"; DestDir: "{app}\tools"; Flags: ignoreversion

[Icons]
Name: "{group}\Chinese AI ATC Pro"; Filename: "{app}\ChineseAiAtc.Host.exe"
Name: "{group}\卸载 Chinese AI ATC Pro"; Filename: "{uninstallexe}"
Name: "{userdesktop}\Chinese AI ATC Pro"; Filename: "{app}\ChineseAiAtc.Host.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "可选任务："; Flags: unchecked
Name: "launchapp"; Description: "安装完成后启动 Chinese AI ATC Pro"; GroupDescription: "可选任务："

[Run]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\tools\detect-environment.ps1"" -InstallRoot ""{app}"" -ReportDirectory ""{localappdata}\ChineseAiAtcPro\installer"""; Flags: runhidden waituntilterminated
Filename: "{app}\ChineseAiAtc.Host.exe"; Description: "启动 Chinese AI ATC Pro"; Flags: nowait postinstall skipifsilent; Tasks: launchapp

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    { Silent uninstall retains user data by default; only an interactive
      explicit Yes deletes %LOCALAPPDATA%\ChineseAiAtcPro (the Host data
      directory). }
    if not UninstallSilent then
      if MsgBox('是否同时删除本机的用户配置、航班记录和备份设置？' + #13#10 +
                '选择“否”会保留这些文件，便于以后重新安装。', mbConfirmation, MB_YESNO) = IDYES then
        DelTree(ExpandConstant('{localappdata}\ChineseAiAtcPro'), True, True, True);
  end;
end;
