; Instalador da Biblioteca. Antes: npm run build e dotnet publish (ver README).
#define Version "1.0.0"

[Setup]
AppId={{8C1F4E52-6B0D-4F3A-9C57-2D8A41E7B9A3}
AppName=Biblioteca
AppVersion={#Version}
DefaultDirName={autopf}\Biblioteca
DisableProgramGroupPage=yes
DefaultGroupName=Biblioteca
OutputDir=Output
OutputBaseFilename=Biblioteca-Instalar-{#Version}
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
; Instalar precisa de administrador; usar o sistema, não.
PrivilegesRequired=admin
CloseApplications=yes

[Languages]
Name: "br"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Dirs]
; Os dados ficam fora da pasta do programa, podem ser gravados por qualquer usuário do PC
; e continuam lá depois de desinstalar.
Name: "{commonappdata}\Biblioteca"; Permissions: users-modify; Flags: uninsneveruninstall

[Icons]
Name: "{autodesktop}\Biblioteca"; Filename: "{app}\Biblioteca.Api.exe"; WorkingDir: "{app}"
Name: "{group}\Biblioteca"; Filename: "{app}\Biblioteca.Api.exe"; WorkingDir: "{app}"
Name: "{group}\Redefinir senha"; Filename: "{app}\Biblioteca.Api.exe"; Parameters: "--redefinir-senha"; WorkingDir: "{app}"
; Abre junto com o Windows.
Name: "{commonstartup}\Biblioteca"; Filename: "{app}\Biblioteca.Api.exe"; WorkingDir: "{app}"

[Run]
Filename: "{app}\Biblioteca.Api.exe"; WorkingDir: "{app}"; Description: "Abrir a Biblioteca"; Flags: postinstall nowait skipifsilent runasoriginaluser

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/f /im Biblioteca.Api.exe"; Flags: runhidden; RunOnceId: "FecharBiblioteca"

[Code]
// O programa não tem janela: fecha antes de trocar os arquivos numa atualização.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /im Biblioteca.Api.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Result := '';
end;
