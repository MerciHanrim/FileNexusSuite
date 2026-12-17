; The installer. Made by tools/package.ps1, which passes Version and App (the folder with the program).

#define Name "File Nexus Suite"

[Setup]
; Never change the AppId: it is how a new version finds the one that is installed.
AppId={{4706BD52-C4B0-4F7C-B187-FB95CDFA7D1D}
AppName={#Name}
AppVersion={#Version}
AppVerName={#Name} {#Version}
AppPublisher=Hanrim
AppPublisherURL=https://github.com/MerciHanrim/FileNexusSuite
AppSupportURL=https://github.com/MerciHanrim/FileNexusSuite/issues
AppUpdatesURL=https://github.com/MerciHanrim/FileNexusSuite/releases
VersionInfoVersion={#Version}
; For the current user only: no administrator rights, and the program can keep its settings next to itself.
PrivilegesRequired=lowest
DefaultDirName={userpf}\{#Name}
DisableProgramGroupPage=yes
DisableDirPage=no
UsePreviousAppDir=yes
MinVersion=10.0.14393
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; The program may still be running in the notification area; its mutex is in App.xaml.cs.
AppMutex=FileNexusSuite.v2
CloseApplications=no
SetupIconFile=..\src\FileNexus.App\Assets\app.ico
UninstallDisplayIcon={app}\FileNexusSuite.exe
UninstallDisplayName={#Name}
WizardStyle=modern dynamic
Compression=lzma2/max
SolidCompression=yes

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ko"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "ja"; MessagesFile: "compiler:Languages\Japanese.isl"
; Not part of Inno Setup 6; taken unchanged from its repository (tag is-6_7_3, Files/Languages/Unofficial).
Name: "zh_cn"; MessagesFile: "ChineseSimplified.isl"
Name: "zh_tw"; MessagesFile: "ChineseTraditional.isl"

; Missing in ChineseTraditional.isl. The others it lacks are about downloads and archives, which are not used here.
[Messages]
zh_tw.RetryCancelSelectAction=選擇操作
zh_tw.RetryCancelRetry=重試(&T)
zh_tw.RetryCancelCancel=取消

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

; Uninstalling removes only these files. The settings stay, and so do the results in Documents.
; The program knows that it is installed by unins000.exe next to it (AppConfig.Installed).
[Files]
Source: "{#App}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
Source: "InnoSetup-LICENSE.txt"; DestDir: "{app}\licenses"; DestName: "InnoSetup.txt"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\{#Name}"; Filename: "{app}\FileNexusSuite.exe"
Name: "{userdesktop}\{#Name}"; Filename: "{app}\FileNexusSuite.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\FileNexusSuite.exe"; Description: "{cm:LaunchProgram,{#Name}}"; Flags: nowait postinstall skipifsilent
