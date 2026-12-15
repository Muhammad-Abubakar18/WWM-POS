; ══════════════════════════════════════════════════════════════════════════════
;   Inno Setup Script — Walk & Wear Mall POS System
;   Version: 2.0.0
; ══════════════════════════════════════════════════════════════════════════════

#define MyAppName "Walk & Wear Mall"
#define MyAppVersion "2.0.0"
#define MyAppPublisher "Walk & Wear Mall"
#define MyAppURL "https://walkandwearmall.com"
#define MyAppExeName "POSBilling.Desktop.exe"
#define MyAppAssocName MyAppName + " File"
#define MyAppAssocExt ".pos"
#define MyAppAssocKey StringChange(MyAppAssocName, " ", "") + MyAppAssocExt

[Setup]
; Unique application identifier GUID
AppId={{E8B7F1B2-74F9-4933-9118-8A3995POSBILLING}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} v{#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=no
ChangesAssociations=yes
OutputBaseFilename=Walk-Wear-Mall-Setup
SetupIconFile=..\assets\logo\WWM-logo.ico
UninstallDisplayIcon={app}\logo\WWM-logo.ico
UninstallDisplayName={#MyAppName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog commandline
OutputDir=..\Installer-Output
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

; Version Information
VersionInfoVersion={#MyAppVersion}
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription={#MyAppName} Setup Installer
VersionInfoTextVersion={#MyAppVersion}
VersionInfoProductVersion={#MyAppVersion}
VersionInfoProductName={#MyAppName}

; Process management: cleanly close running instances during update/reinstall
CloseApplications=yes
RestartApplications=no
AppMutex=POSBillingDesktopAppMutex

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Dirs]
; Ensure all application, documentation, asset, and log folders exist
Name: "{app}\Documentation"
Name: "{app}\Credentials"
Name: "{app}\Support"
Name: "{app}\logo"
Name: "{app}\logs"
Name: "{app}\OCR"

[Files]
; ── Main Standalone Application Binaries & Published Assets ──────────────────
Source: "..\publish\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

; ── Branding & Logo Assets ───────────────────────────────────────────────────
Source: "..\assets\logo\WWM-logo.ico"; DestDir: "{app}\logo"; Flags: ignoreversion
Source: "..\assets\logo\WWM-logo.png"; DestDir: "{app}\logo"; Flags: ignoreversion
Source: "..\assets\logo\WWM-logo-bgR.png"; DestDir: "{app}\logo"; Flags: ignoreversion

; ── AI OCR Scanner Setup Utility ─────────────────────────────────────────────
Source: "..\install-ocr-scanner.bat"; DestDir: "{app}"; Flags: ignoreversion

; ── Comprehensive Documentation Files ────────────────────────────────────────
Source: "Documentation\User_Manual.txt";          DestDir: "{app}\Documentation"; Flags: ignoreversion
Source: "Documentation\Admin_Manual.txt";         DestDir: "{app}\Documentation"; Flags: ignoreversion
Source: "Documentation\Backup_Restore_Guide.txt"; DestDir: "{app}\Documentation"; Flags: ignoreversion
Source: "Documentation\Troubleshooting.txt";      DestDir: "{app}\Documentation"; Flags: ignoreversion

; ── Initial Credentials & Guides ─────────────────────────────────────────────
Source: "Credentials\Initial_Admin_Credentials.txt"; DestDir: "{app}\Credentials"; Flags: ignoreversion

; ── Support Information & Helpdesk ───────────────────────────────────────────
Source: "Support\Support_Information.txt"; DestDir: "{app}\Support"; Flags: ignoreversion

[Icons]
; Main application shortcuts
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\logo\WWM-logo.ico"
Name: "{group}\Documentation\User Manual"; Filename: "{app}\Documentation\User_Manual.txt"
Name: "{group}\Documentation\Admin Manual"; Filename: "{app}\Documentation\Admin_Manual.txt"
Name: "{group}\Documentation\Backup & Restore Guide"; Filename: "{app}\Documentation\Backup_Restore_Guide.txt"
Name: "{group}\Documentation\Troubleshooting Guide"; Filename: "{app}\Documentation\Troubleshooting.txt"
Name: "{group}\Initial Credentials & Logins"; Filename: "{app}\Credentials\Initial_Admin_Credentials.txt"
Name: "{group}\Support & Contact Details"; Filename: "{app}\Support\Support_Information.txt"
Name: "{group}\Setup Offline AI Bill Scanner"; Filename: "{app}\install-ocr-scanner.bat"; IconFilename: "{app}\logo\WWM-logo.ico"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon; IconFilename: "{app}\logo\WWM-logo.ico"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
