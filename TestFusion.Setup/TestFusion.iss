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
english.PreparationTime=Elapsed: %1 | Estimated remaining: %2
dutch.PreparationTime=Verstreken: %1 | Geschatte resterende tijd: %2
english.PreparationTimeRecalculating=recalculating...
dutch.PreparationTimeRecalculating=wordt opnieuw geschat...
english.PreparationMinutes=about %1 min
dutch.PreparationMinutes=ongeveer %1 min
english.PreparationUnderMinute=less than 1 min
dutch.PreparationUnderMinute=minder dan 1 min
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
const
  DefaultPreparationUnitTime = 15000;
  DefaultPreparationWeight = 4;

var
  PayloadExtracted: Boolean;
  PreparationStatus: TNewStaticText;
  PreparationProgress: TNewProgressBar;
  PreparationTimeLabel: TNewStaticText;
  PreparationTimerId: UINT_PTR;
  PreparationStartedAt, PreparationStepStartedAt, CompletedPreparationTime: Int64;
  PreparationStep, CompletedPreparationWeight: Integer;

function PreparationTickCount: Int64;
external 'GetTickCount64@kernel32.dll stdcall';

function PreparationSetTimer(hWnd: HWND; nIDEvent: UINT_PTR; uElapse: UINT; lpTimerFunc: NativeInt): UINT_PTR;
external 'SetTimer@user32.dll stdcall';

function PreparationKillTimer(hWnd: HWND; nIDEvent: UINT_PTR): Integer;
external 'KillTimer@user32.dll stdcall';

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

  PreparationTimeLabel := TNewStaticText.Create(WizardForm);
  PreparationTimeLabel.Parent := WizardForm.PreparingPage;
  PreparationTimeLabel.AutoSize := False;
  PreparationTimeLabel.WordWrap := True;
  PreparationTimeLabel.Left := PreparationProgress.Left;
  PreparationTimeLabel.Top := PreparationProgress.Top + PreparationProgress.Height + ScaleY(8);
  PreparationTimeLabel.Width := PreparationProgress.Width;
  PreparationTimeLabel.Height := ScaleY(34);
  PreparationTimeLabel.Anchors := [akLeft, akTop, akRight];
  PreparationTimeLabel.Visible := False;
end;

function PreparationWeight(Step: Integer): Integer;
begin
  // Relative work estimates only; the pace is measured from the current installation.
  case Step of
    1: Result := 4;
    2: Result := 2;
    3: Result := 4;
    4: Result := 1;
    5: Result := 2;
    6: Result := 1;
    else Result := 0;
  end;
end;

function FormatPreparationElapsed(Seconds: Int64): String;
var
  MinutesText, SecondsText: String;
begin
  MinutesText := IntToStr(Seconds div 60);
  SecondsText := IntToStr(Seconds mod 60);
  if Length(MinutesText) < 2 then MinutesText := '0' + MinutesText;
  if Length(SecondsText) < 2 then SecondsText := '0' + SecondsText;
  Result := MinutesText + ':' + SecondsText;
end;

procedure UpdatePreparationTime;
var
  NowTick, UnitTime, StepBudget, StepElapsed, Remaining: Int64;
  ActiveStep, I: Integer;
  Estimate: String;
begin
  NowTick := PreparationTickCount;
  ActiveStep := PreparationStep;
  if ActiveStep = 0 then begin
    if PayloadExtracted then ActiveStep := 2
    else ActiveStep := 1;
  end;

  // Start with a rough estimate and give measured phases increasingly more weight.
  UnitTime := (CompletedPreparationTime + DefaultPreparationUnitTime * DefaultPreparationWeight) div (CompletedPreparationWeight + DefaultPreparationWeight);
  if UnitTime < 1000 then UnitTime := 1000;
  StepBudget := UnitTime * PreparationWeight(ActiveStep);
  StepElapsed := NowTick - PreparationStepStartedAt;

  if StepElapsed >= StepBudget then
    Estimate := CustomMessage('PreparationTimeRecalculating')
  else begin
    Remaining := StepBudget - StepElapsed;
    for I := ActiveStep + 1 to 6 do
      Remaining := Remaining + UnitTime * PreparationWeight(I);
    if Remaining < 60000 then
      Estimate := CustomMessage('PreparationUnderMinute')
    else
      Estimate := FmtMessage(CustomMessage('PreparationMinutes'), [IntToStr((Remaining + 59999) div 60000)]);
  end;

  PreparationTimeLabel.Caption := FmtMessage(CustomMessage('PreparationTime'), [FormatPreparationElapsed((NowTick - PreparationStartedAt) div 1000), Estimate]);
  PreparationTimeLabel.Update;
end;

procedure PreparationTimerTick(Arg1: HWND; Arg2: UINT; Arg3: UINT_PTR; Arg4: DWORD);
begin
  if PreparationTimerId <> 0 then UpdatePreparationTime;
end;

procedure SetPreparationStatus(const Key: String; Step: Integer);
var
  NowTick: Int64;
begin
  if Step > PreparationStep then begin
    NowTick := PreparationTickCount;
    if PreparationStep > 0 then begin
      CompletedPreparationTime := CompletedPreparationTime + (NowTick - PreparationStepStartedAt);
      CompletedPreparationWeight := CompletedPreparationWeight + PreparationWeight(PreparationStep);
    end;
    PreparationStep := Step;
    PreparationStepStartedAt := NowTick;
  end;
  PreparationStatus.Caption := FmtMessage(CustomMessage('PreparationStage'), [IntToStr(Step), CustomMessage(Key)]);
  UpdatePreparationTime;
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
  PreparationStartedAt := PreparationTickCount;
  PreparationStepStartedAt := PreparationStartedAt;
  PreparationStep := 0;
  CompletedPreparationTime := 0;
  CompletedPreparationWeight := 0;
  PreparationStatus.Visible := True;
  PreparationProgress.Style := npbstMarquee;
  PreparationProgress.Visible := True;
  PreparationTimeLabel.Visible := True;
  try
    UpdatePreparationTime;
    try
      PreparationTimerId := PreparationSetTimer(0, 0, 1000, CreateCallback(@PreparationTimerTick));
      if PreparationTimerId = 0 then Log('Could not start preparation time display timer');
    except
      Log('Could not start preparation time display timer: ' + GetExceptionMessage);
    end;
    Result := RunPreparation(NeedsRestart);
  finally
    if PreparationTimerId <> 0 then begin
      PreparationKillTimer(0, PreparationTimerId);
      PreparationTimerId := 0;
    end;
    PreparationTimeLabel.Visible := False;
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
