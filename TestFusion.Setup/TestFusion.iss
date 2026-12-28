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
UsePreviousAppDir=yes
DisableDirPage=auto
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
english.PreparationStage=Step %1 of 6: %2
dutch.PreparationStage=Stap %1 van 6: %2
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
  PreparationStatus: TNewStaticText;
  PreparationProgress: TNewProgressBar;

procedure InitializeWizard;
begin
  PreparationStatus := TNewStaticText.Create(WizardForm);
  PreparationStatus.Parent := WizardForm.PreparingPage;
  PreparationStatus.AutoSize := False;
  PreparationStatus.WordWrap := True;
  PreparationStatus.Left := 0;
  PreparationStatus.Top := ScaleY(12);
  PreparationStatus.Width := WizardForm.PreparingPage.ClientWidth;
  PreparationStatus.Height := ScaleY(34);
  PreparationStatus.Anchors := [akLeft, akTop, akRight];
  PreparationStatus.Visible := False;

  PreparationProgress := TNewProgressBar.Create(WizardForm);
  PreparationProgress.Parent := WizardForm.PreparingPage;
  PreparationProgress.Left := PreparationStatus.Left;
  PreparationProgress.Top := PreparationStatus.Top + PreparationStatus.Height + ScaleY(6);
  PreparationProgress.Width := PreparationStatus.Width;
  PreparationProgress.Height := ScaleY(18);
  PreparationProgress.Anchors := [akLeft, akTop, akRight];
  PreparationProgress.Visible := False;
end;

procedure SetPreparationStatus(const Key: String; Step: Integer);
begin
  PreparationStatus.Caption := FmtMessage(CustomMessage('PreparationStage'),
    [IntToStr(Step), CustomMessage(Key)]);
  PreparationStatus.Update;
  PreparationProgress.Update;
  WizardForm.Update;
end;

function PowerShellPath: String;
begin
  Result := ExpandConstant('{sysnative}\WindowsPowerShell\v1.0\powershell.exe');
  if not FileExists(Result) then
    Result := ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe');
end;

procedure SetupOutput(const S: String; const Error, FirstLine: Boolean);
begin
  Log(S);
  if S = 'TFSETUP:prerequisites' then SetPreparationStatus('Prerequisites', 2)
  else if S = 'TFSETUP:database' then SetPreparationStatus('Database', 3)
  else if S = 'TFSETUP:synchronization' then SetPreparationStatus('Synchronization', 4)
  else if S = 'TFSETUP:desktop' then SetPreparationStatus('Desktop', 5)
  else if S = 'TFSETUP:starting' then SetPreparationStatus('Starting', 6);
end;

function RunPreparation(var NeedsRestart: Boolean): String;
var
  Payload, Params: String;
  ResultCode: Integer;
begin
  Result := '';
  NeedsRestart := False;
  try
    if not PayloadExtracted then begin
      SetPreparationStatus('Extracting', 1);
      ExtractTemporaryFiles('{tmp}\payload\*');
      PayloadExtracted := True;
    end;
    SetPreparationStatus('Prerequisites', 2);
    Payload := ExpandConstant('{tmp}\payload');
    Params := '-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "' +
      Payload + '\Manage-Installation.ps1" -Action Install -InstallRoot "' + ExpandConstant('{app}') + '"';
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

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  PreparationStatus.Visible := True;
  PreparationProgress.Style := npbstMarquee;
  PreparationProgress.Visible := True;
  try
    Result := RunPreparation(NeedsRestart);
  finally
    PreparationProgress.Visible := False;
    PreparationProgress.Style := npbstNormal;
    PreparationStatus.Visible := False;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Params: String;
  ResultCode: Integer;
begin
  if CurUninstallStep = usUninstall then begin
    Params := '-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "' +
      ExpandConstant('{app}\Setup\Manage-Installation.ps1') + '" -Action Uninstall -InstallRoot "' + ExpandConstant('{app}') + '"';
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
