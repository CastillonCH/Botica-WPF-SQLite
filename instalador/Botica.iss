; Instalador del Sistema Botica (Inno Setup 6)
#define Nombre "Botica"
#define Version "2.0.0"
#define Autor "David Antony Castillon Chumpitaz"
#define Exe "Botica.exe"

[Setup]
AppId={{3F8C2D71-9B4E-4A65-8E2C-5D1A7F9B0C64}
AppName={#Nombre}
AppVersion={#Version}
AppVerName={#Nombre} {#Version}
AppPublisher={#Autor}
AppCopyright=© 2026 {#Autor}
DefaultDirName={autopf}\Botica
DefaultGroupName={#Nombre}
DisableProgramGroupPage=yes
; Se instala para el usuario actual sin pedir permisos de administrador.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=Salida
OutputBaseFilename=Botica-Instalador-{#Version}
SetupIconFile=..\Botica.App\Recursos\botica.ico
UninstallDisplayIcon={app}\{#Exe}
UninstallDisplayName={#Nombre}
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
CloseApplications=yes

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "escritorio"; Description: "Crear un acceso directo en el escritorio"; GroupDescription: "Accesos directos:"

[Files]
Source: "..\publicar\{#Exe}"; DestDir: "{app}"; Flags: ignoreversion
; Fuentes que usan los reportes PDF
Source: "..\publicar\LatoFont\*"; DestDir: "{app}\LatoFont"; Flags: ignoreversion recursesubdirs skipifsourcedoesntexist

[Icons]
Name: "{group}\{#Nombre}"; Filename: "{app}\{#Exe}"
Name: "{group}\Desinstalar {#Nombre}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#Nombre}"; Filename: "{app}\{#Exe}"; Tasks: escritorio

[Run]
Filename: "{app}\{#Exe}"; Description: "Abrir {#Nombre}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Los datos de la botica (%LOCALAPPDATA%\Botica) NO se borran al desinstalar.
Type: filesandordirs; Name: "{app}"
