#ifndef PayloadDir
  #error Run Build-Installer.ps1 to prepare the installer payload.
#endif
#ifndef InstallerOutput
  #error Run Build-Installer.ps1 to set the output directory.
#endif
#ifndef AppVersion
  #error Specify the release version through Build-Installer.ps1.
#endif
#ifndef NumericVersion
  #error Specify the release version through Build-Installer.ps1.
#endif

[Setup]
AppId={{61F8AAF2-58B3-4100-B06A-63852BDEA0A6}
AppName=TestFusion
AppVersion={#AppVersion}
VersionInfoVersion={#NumericVersion}
DefaultDirName={autopf}\TestFusion
UsePreviousAppDir=no
DisableDirPage=yes
DefaultGroupName=TestFusion
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\Desktop\TestFusion.Maui.exe
PrivilegesRequired=admin
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.19041
OutputDir={#InstallerOutput}
OutputBaseFilename=TestFusion-Setup-{#AppVersion}-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupLogging=yes
UninstallLogging=yes
CloseApplications=no
RestartApplications=no
ExtraDiskSpaceRequired=2147483648

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "dutch"; MessagesFile: "compiler:Languages\Dutch.isl"

[CustomMessages]
english.ConfigureCarbonX=Configure CarbonX in TestFusion now (or uncheck to do it later)
dutch.ConfigureCarbonX=CarbonX nu in TestFusion instellen (of vink uit om dit later te doen)
english.DesktopShortcut=Create a desktop shortcut
dutch.DesktopShortcut=Een snelkoppeling op het bureaublad maken
english.Extracting=Preparing installation files...
dutch.Extracting=Installatiebestanden voorbereiden...
english.Prerequisites=Checking required Windows components...
dutch.Prerequisites=Vereiste Windows-onderdelen controleren...
english.Database=Preparing the local database...
dutch.Database=Lokale database voorbereiden...
english.Synchronization=Installing automatic synchronization...
dutch.Synchronization=Automatische synchronisatie installeren...
english.Desktop=Installing TestFusion...
dutch.Desktop=TestFusion installeren...
english.Starting=Starting automatic synchronization...
dutch.Starting=Automatische synchronisatie starten...
english.RestartRequired=Windows needs to restart before installation can continue. Run setup again after restarting.
dutch.RestartRequired=Windows moet opnieuw opstarten voordat de installatie verder kan. Start het installatieprogramma daarna opnieuw.
english.FixedDirectory=TestFusion must be installed in its standard Program Files directory.
dutch.FixedDirectory=TestFusion moet in de standaardmap Program Files worden geïnstalleerd.
english.SetupFailed=TestFusion could not be installed. Close TestFusion if it is open and check the setup log for details. Existing application data has not been deleted.
dutch.SetupFailed=TestFusion kon niet worden geïnstalleerd. Sluit TestFusion als het geopend is en raadpleeg het installatielogboek. Bestaande applicatiegegevens zijn niet verwijderd.
english.RemoveFailed=TestFusion could not be removed completely. Close the application and check the uninstall log.
dutch.RemoveFailed=TestFusion kon niet volledig worden verwijderd. Sluit de applicatie en raadpleeg het de-installatielogboek.
english.RemoveData=Also permanently delete all local TestFusion data, including reports, database backups, settings, credentials, encryption keys and logs?%n%nYes: delete these data permanently.%nNo: keep these data for a future installation.
dutch.RemoveData=Ook alle lokale TestFusion-gegevens definitief verwijderen, inclusief rapporten, databaseback-ups, instellingen, inloggegevens, encryptiesleutels en logbestanden?%n%nJa: deze gegevens definitief verwijderen.%nNee: deze gegevens bewaren voor een volgende installatie.

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopShortcut}"

[Files]
Source: "{#PayloadDir}\*"; DestDir: "{tmp}\payload"; Flags: dontcopy noencryption recursesubdirs
Source: "{#PayloadDir}\Manage-Installation.ps1"; DestDir: "{app}\Setup"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\TestFusion"; Filename: "{app}\Desktop\TestFusion.Maui.exe"; WorkingDir: "{app}\Desktop"
Name: "{autodesktop}\TestFusion"; Filename: "{app}\Desktop\TestFusion.Maui.exe"; WorkingDir: "{app}\Desktop"; Tasks: desktopicon

[Run]
Filename: "{app}\Desktop\TestFusion.Maui.exe"; Parameters: "--configure-carbonx"; WorkingDir: "{app}\Desktop"; Description: "{cm:ConfigureCarbonX}"; Flags: postinstall nowait skipifsilent runasoriginaluser

[Code]
var
  PayloadExtracted: Boolean;

function PowerShellPath: String;
begin
  Result := ExpandConstant('{sysnative}\WindowsPowerShell\v1.0\powershell.exe');
  if not FileExists(Result) then
    Result := ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe');
end;

procedure SetupOutput(const S: String; const Error, FirstLine: Boolean);
var
  Key: String;
begin
  Log(S);
  if S = 'TFSETUP:prerequisites' then Key := 'Prerequisites'
  else if S = 'TFSETUP:database' then Key := 'Database'
  else if S = 'TFSETUP:synchronization' then Key := 'Synchronization'
  else if S = 'TFSETUP:desktop' then Key := 'Desktop'
  else if S = 'TFSETUP:starting' then Key := 'Starting'
  else Key := '';
  if Key <> '' then begin
    WizardForm.PreparingLabel.Caption := CustomMessage(Key);
    WizardForm.PreparingLabel.Update;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Payload, Params: String;
  ResultCode: Integer;
begin
  Result := '';
  NeedsRestart := False;
  if CompareText(ExpandConstant('{app}'), ExpandConstant('{autopf}\TestFusion')) <> 0 then begin
    Result := CustomMessage('FixedDirectory');
    exit;
  end;
  try
    if not PayloadExtracted then begin
      WizardForm.PreparingLabel.Caption := CustomMessage('Extracting');
      WizardForm.PreparingLabel.Update;
      ExtractTemporaryFiles('{tmp}\payload\*');
      PayloadExtracted := True;
    end;
    Payload := ExpandConstant('{tmp}\payload');
    Params := '-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "' +
      Payload + '\Manage-Installation.ps1" -Action Install';
    if not ExecAndLogOutput(PowerShellPath, Params, Payload, SW_HIDE, ewWaitUntilTerminated, ResultCode, @SetupOutput) then begin
      Result := CustomMessage('SetupFailed');
      exit;
    end;
    if ResultCode = 3010 then begin
      NeedsRestart := True;
      Result := CustomMessage('RestartRequired');
    end else if ResultCode <> 0 then begin
      Result := CustomMessage('SetupFailed');
    end;
  except
    Log(GetExceptionMessage);
    Result := CustomMessage('SetupFailed');
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Params: String;
  ResultCode: Integer;
begin
  if CurUninstallStep = usUninstall then begin
    Params := '-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "' +
      ExpandConstant('{app}\Setup\Manage-Installation.ps1') + '" -Action Uninstall';
    if not UninstallSilent then begin
      if MsgBox(CustomMessage('RemoveData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        Params := Params + ' -RemoveData';
    end;
    if not ExecAndLogOutput(PowerShellPath, Params, ExpandConstant('{app}\Setup'), SW_HIDE,
      ewWaitUntilTerminated, ResultCode, nil) then begin
      SuppressibleMsgBox(CustomMessage('RemoveFailed'), mbError, MB_OK, IDOK);
      Abort;
    end;
    if ResultCode <> 0 then begin
      SuppressibleMsgBox(CustomMessage('RemoveFailed'), mbError, MB_OK, IDOK);
      Abort;
    end;
  end;
end;
