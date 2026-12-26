[Setup]
AppId={{B48C17F3-9E2A-4D89-A6D1-5832E7C40F91}}
AppName=Cinderella
AppVersion={#AppVersion}
AppPublisher=Cinderella
AppPublisherURL=https://github.com/{#GitHubRepository}
AppUpdatesURL=https://github.com/{#GitHubRepository}/releases
DefaultDirName={localappdata}\Programs\Cinderella
DefaultGroupName=Cinderella
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19045
AppMutex=Local\Cinderella.SingleInstance
UninstallDisplayIcon={app}\Cinderella.exe
SetupIconFile=..\src\Cinderella.Host\Assets\cinderella.ico
OutputDir={#OutputDirectory}
OutputBaseFilename=Cinderella-{#AppVersion}-win-x64-setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "chinesesimplified"; MessagesFile: "Languages\ChineseSimplified.isl"

[CustomMessages]
chinesesimplified.WebView2Required=安装 Cinderella 需要 Microsoft Edge WebView2 运行时。要打开微软下载页面吗？安装运行时后，请重新运行此安装程序。

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PayloadDirectory}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Cinderella"; Filename: "{app}\Cinderella.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\Cinderella"; Filename: "{app}\Cinderella.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\Cinderella.exe"; Description: "{cm:LaunchProgram,Cinderella}"; Flags: nowait postinstall skipifsilent

[Code]
const
  WebView2Client = 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  WebView2Download = 'https://developer.microsoft.com/microsoft-edge/webview2/#download';

function HasWebView2(const RootKey: Integer): Boolean;
var
  Version: String;
begin
  Result := RegQueryStringValue(RootKey, WebView2Client, 'pv', Version) and
    (Version <> '') and (Version <> '0.0.0.0');
end;

function InitializeSetup(): Boolean;
var
  ErrorCode: Integer;
begin
  Result := HasWebView2(HKLM32) or HasWebView2(HKLM64) or
    HasWebView2(HKCU32) or HasWebView2(HKCU64);
  if not Result then
  begin
    if WizardSilent() then
      Log('Microsoft Edge WebView2 Runtime is required.')
    else
      if MsgBox(CustomMessage('WebView2Required'), mbConfirmation, MB_YESNO) = IDYES then
        ShellExec('open', WebView2Download, '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode);
  end;
end;
