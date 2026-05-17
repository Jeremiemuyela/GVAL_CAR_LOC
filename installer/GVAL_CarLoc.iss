; Inno Setup 6 — installeur pour GVAL CarLoc
;
; Étape A — publication (.NET 8), à lancer depuis la racine du dépôt GVAL_CAR_LOC :
;
;   Autonome (recommandé : pas besoin d’installer le runtime sur le PC client, fichier plus lourd) :
;   dotnet publish src\GVAL.CarLoc\GVAL.CarLoc.csproj -c Release -r win-x64 --self-contained true ^
;     -p:PublishSingleFile=false -o src\GVAL.CarLoc\bin\Publish\win-x64
;
;   Avec runtime déjà installé sur le poste (.NET 8 Desktop Runtime) :
;   dotnet publish src\GVAL.CarLoc\GVAL.CarLoc.csproj -c Release -r win-x64 --self-contained false ^
;     -o src\GVAL.CarLoc\bin\Publish\win-x64
;
; Étape B — Compiler ce script : ouvrir dans Inno Setup et F9, ou :
;   "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer\GVAL_CarLoc.iss

#define MyAppName "GVAL CarLoc"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "GVAL"
#define MyAppExeName "GVAL.CarLoc.exe"
; Dossier produit par `dotnet publish` (chemin relatif à ce fichier .iss)
#define PublishDir "..\src\GVAL.CarLoc\bin\Publish\win-x64"

[Setup]
AppId={{8F2E1C9A-4B3D-5E6F-7081-92A3B4C5D6E7}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
OutputDir=.
OutputBaseFilename=GVAL_CarLoc_Setup_{#MyAppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
ArchitecturesInstallIn64BitMode=x64
DisableProgramGroupPage=yes

[Languages]
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "desktopicon"; Description: "Créer un raccourci sur le bureau"; GroupDescription: "Raccourcis:"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Lancer {#MyAppName}"; Flags: nowait postinstall skipifsilent
