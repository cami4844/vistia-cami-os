#define AppVersion "1.3.0"
#define PublishDir "..\publish\1.3.0\Windows"
#define OutputDir "..\publish\1.3.0"

[Setup]
AppId={{A5B5A1A2-76E0-4A59-967C-51A71A100700}
AppName=Vistia
AppVersion={#AppVersion}
AppVerName=Vistia {#AppVersion}
AppPublisher=Cami-OS
AppPublisherURL=https://github.com/cami4844/vistia-cami-os
AppSupportURL=https://github.com/cami4844/vistia-cami-os/issues
AppUpdatesURL=https://github.com/cami4844/vistia-cami-os/releases/latest
DefaultDirName={localappdata}\Programs\Vistia
DefaultGroupName=Vistia
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir={#OutputDir}
OutputBaseFilename=Vistia-{#AppVersion}-Setup
SetupIconFile=..\icon.ico
UninstallDisplayIcon={app}\Vistia.exe
Compression=lzma2/ultra64
SolidCompression=yes
LZMAUseSeparateProcess=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no
AppMutex=Vistia.InstanciaUnica
VersionInfoVersion=1.3.0.0
VersionInfoCompany=Cami-OS
VersionInfoDescription=Instalador de Vistia {#AppVersion}
VersionInfoProductName=Vistia
VersionInfoProductVersion={#AppVersion}

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "LEEME_VISTIA.md,SHA256.txt"

[Icons]
Name: "{autoprograms}\Vistia"; Filename: "{app}\Vistia.exe"; IconFilename: "{app}\icon.ico"
Name: "{autodesktop}\Vistia"; Filename: "{app}\Vistia.exe"; IconFilename: "{app}\icon.ico"

[Run]
Filename: "{app}\Vistia.exe"; Description: "Abrir Vistia"; Flags: nowait postinstall skipifsilent unchecked

[Code]
// Vistia 1.3.0 publica autocontenido (.NET 10 incluido): solo se comprueba WebView2.
function WebView2EnRaiz(Raiz: Integer; const Subclave: String): Boolean;
var
  Version: String;
begin
  Result := RegQueryStringValue(Raiz, Subclave, 'pv', Version) and
            (Version <> '') and (Version <> '0.0.0.0');
end;

function TieneWebView2(): Boolean;
begin
  Result := WebView2EnRaiz(HKLM,
    'SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}') or
    WebView2EnRaiz(HKCU,
    'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}');
end;

function EjecutarRequisito(const Ruta, Argumentos: String; var Reinicio: Boolean): Boolean;
var
  Codigo: Integer;
begin
  Result := Exec(Ruta, Argumentos, '', SW_HIDE, ewWaitUntilTerminated, Codigo);
  if Result then
  begin
    if Codigo = 3010 then Reinicio := True;
    Result := (Codigo = 0) or (Codigo = 3010);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Descargado: String;
begin
  Result := '';
  NeedsRestart := False;
  try
    if not TieneWebView2() then
    begin
      WizardForm.StatusLabel.Caption := 'Descargando Microsoft Edge WebView2...';
      DownloadTemporaryFile(
        'https://go.microsoft.com/fwlink/p/?LinkId=2124703',
        'MicrosoftEdgeWebview2Setup.exe', '', nil);
      Descargado := ExpandConstant('{tmp}\MicrosoftEdgeWebview2Setup.exe');
      if not EjecutarRequisito(Descargado, '/silent /install', NeedsRestart) then
      begin
        Result := 'No se pudo instalar Microsoft Edge WebView2. Revisa internet y vuelve a intentarlo.';
        Exit;
      end;
    end;
  except
    Result := 'No se pudieron preparar los requisitos: ' + GetExceptionMessage();
  end;
end;
