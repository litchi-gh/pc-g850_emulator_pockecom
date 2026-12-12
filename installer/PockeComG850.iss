; SPDX-License-Identifier: GPL-2.0-or-later
; Made after PockeCom_PC-E500/Emulator/installer/PockeComE500.iss (2026-12-04), for the PC-G850 emulator.
; The PC-G850 emulator's installer (Inno Setup 6). Built by package.ps1, which
; passes the version: ISCC /DAppVersion=0.1.0 installer\PockeComG850.iss
;
; Installed for the current user (no administrator) by default, or for all
; users on request. Either way the program only goes here; ROMs, settings, RAM
; and state live per user in %LocalAppData%\PockeComG850, because Program
; Files cannot be written by a user. The marker file beside the executable is
; what tells the program that it was installed (see src/shared/AppFolders.cs).
; The AppId is the PC-G850's own (not the PC-E500's): the two install side by side.
;
; PC-G850 エミュレータのインストーラー（Inno Setup 6）。package.ps1 が版を渡してビルドする。
; 既定は自分だけ（管理者の権限なし）、選べばすべてのユーザーにインストールする。
; どちらでもデータは利用者ごとの %LocalAppData%\PockeComG850 に置く。exe の横の目印のファイルで、
; プログラムはインストール版だと分かる（src/shared/AppFolders.cs を参照）。
; AppId は PC-G850 のもの（PC-E500 とは別）なので、2 つは並べて入れられる。

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#define AppName "PC-G850 Emulator (PokeComG850)"
#ifndef AppSource
  #define AppSource "..\dist\stage"
#endif
#define Repository "https://github.com/litchi-gh/pc-g850_emulator_pockecom"

[Setup]
AppId={{9362D5DF-8FC3-4D46-AEB7-F01B6D36BB20}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=litchi-gh
AppPublisherURL={#Repository}
AppSupportURL={#Repository}/issues
AppUpdatesURL={#Repository}/releases
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\PockeComG850
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
; Current user by default; the first page offers all users (administrator).
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
LicenseFile=..\LICENSE
SetupIconFile=..\src\avalonia\app.ico
UninstallDisplayIcon={app}\PC-G850.exe
UninstallDisplayName={#AppName}
OutputDir=..\dist
OutputBaseFilename=PC-G850-Emulator-{#AppVersion}-win-x64-setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; A running emulator is asked to close (it saves its RAM and state as it does).
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
japanese.DataFolder=PC-G850 Emulator のデータフォルダ
english.DataFolder=PC-G850 Emulator data folder
japanese.OpenRomFolder=ROM を置く rom フォルダを開く
english.OpenRomFolder=Open the rom folder to put a ROM in

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; package.ps1 gathers the release's files into one folder, the same one the zip
; is made from (PC-G850.exe, pokecom-g850.exe, the core, the manual, the
; licences and an empty rom folder), so the two always carry the same files.
; package.ps1 が集めたフォルダ（zip と同じ中身）をそのまま入れる。
Source: "{#AppSource}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
Source: "PockeComG850.installed"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\PC-G850 Emulator"; Filename: "{app}\PC-G850.exe"
; Opens the data folder of whoever clicks it, even when installed for all users.
Name: "{autoprograms}\{cm:DataFolder}"; Filename: "{app}\PC-G850.exe"; Parameters: "--open-folder"
Name: "{autodesktop}\PC-G850 Emulator"; Filename: "{app}\PC-G850.exe"; Tasks: desktopicon

[Run]
; Offered only while the rom folder has no ROM: a first installation, mostly.
Filename: "{app}\PC-G850.exe"; Parameters: "--open-folder rom"; Description: "{cm:OpenRomFolder}"; Flags: postinstall nowait skipifsilent runasoriginaluser; Check: NoRomYet
Filename: "{app}\PC-G850.exe"; Description: "{cm:LaunchProgram,PC-G850 Emulator}"; Flags: postinstall nowait skipifsilent runasoriginaluser

; The data folder is the user's, and stays on uninstall: only what was
; installed is removed. データフォルダは利用者のものなので、アンインストールでも残す。

[Code]
// True while %LocalAppData%\PockeComG850\rom holds no ROM image (.rom, or .bin as the emulator also takes).
function NoRomYet: Boolean;
var
  Folder: String;
  Found: TFindRec;
begin
  Folder := ExpandConstant('{localappdata}\PockeComG850\rom');
  Result := True;
  if FindFirst(Folder + '\*.rom', Found) then
  begin
    Result := False;
    FindClose(Found);
  end
  else if FindFirst(Folder + '\*.bin', Found) then
  begin
    Result := False;
    FindClose(Found);
  end;
end;
