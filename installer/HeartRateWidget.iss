; Inno Setup script. Built by CI (.github/workflows/build.yml); locally:
;   dotnet publish -c Release -r win-x64 -o publish
;   iscc /DAppVersion=0.1.0 /DSourceDir=..\publish installer\HeartRateWidget.iss

#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish"
#endif

[Setup]
AppId={{6F1C2B7E-3D4A-4E8B-9C21-8A7F5D3E1B90}
AppName=Heart Rate Widget
AppVersion={#AppVersion}
AppVerName=Heart Rate Widget {#AppVersion}
AppPublisher=DevelMagic s.r.o.
DefaultDirName={localappdata}\Programs\HeartRateWidget
DefaultGroupName=Heart Rate Widget
DisableProgramGroupPage=yes
; Per-user install: no admin prompt.
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\dist
OutputBaseFilename=HeartRateWidget-Setup-{#AppVersion}
UninstallDisplayIcon={app}\HeartRateWidget.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "autostart"; Description: "Start with Windows"; GroupDescription: "Other:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\HeartRateWidget.exe"; DestDir: "{app}"; Flags: ignoreversion
; Previews for the "Choose a design" page, used only during setup.
Source: "design-classic.bmp"; Flags: dontcopy
Source: "design-wasteland.bmp"; Flags: dontcopy
Source: "design-steampunk.bmp"; Flags: dontcopy

[Icons]
Name: "{group}\Heart Rate Widget"; Filename: "{app}\HeartRateWidget.exe"
Name: "{group}\Heart Rate Widget (demo)"; Filename: "{app}\HeartRateWidget.exe"; Parameters: "--demo"
Name: "{userdesktop}\Heart Rate Widget"; Filename: "{app}\HeartRateWidget.exe"; Tasks: desktopicon
Name: "{userstartup}\Heart Rate Widget"; Filename: "{app}\HeartRateWidget.exe"; Tasks: autostart

[Run]
Filename: "{app}\HeartRateWidget.exe"; Description: "{cm:LaunchProgram,Heart Rate Widget}"; Flags: nowait postinstall skipifsilent

[Code]
// Two extra wizard pages:
//   "Choose a design" (before installing): saved with HeartRateWidget.exe --configure --theme <id>.
//   "Connect your watch" (after installing): HeartRateWidget.exe --find-watch scans over Bluetooth, and the
//   watch it finds is saved with --configure --name, so the widget connects to that watch.
const
  DesignCount = 3;

var
  DesignPage, WatchPage: TWizardPage;
  DesignIds: array[0..2] of String;
  DesignRadios: array[0..2] of TNewRadioButton;
  WatchStatus: TNewStaticText;
  SearchButton: TNewButton;

function AppExe: String;
begin
  Result := ExpandConstant('{app}\HeartRateWidget.exe');
end;

procedure DesignImageClick(Sender: TObject);
begin
  DesignRadios[TComponent(Sender).Tag].Checked := True;
end;

function SelectedDesign: String;
var
  I: Integer;
begin
  Result := 'classic';
  for I := 0 to DesignCount - 1 do
    if DesignRadios[I].Checked then
      Result := DesignIds[I];
end;

procedure CreateDesignPage;
var
  I, ColWidth, Gap, ImgHeight: Integer;
  Image: TBitmapImage;
  Labels: array[0..2] of String;
  Previous: String;
begin
  DesignIds[0] := 'classic';   Labels[0] := 'Classic';
  DesignIds[1] := 'wasteland'; Labels[1] := 'Wasteland';
  DesignIds[2] := 'steampunk'; Labels[2] := 'Steampunk';
  Previous := GetPreviousData('Design', 'classic');

  DesignPage := CreateCustomPage(wpSelectTasks, 'Choose a design',
    'Pick how the widget looks. You can change it later: right-click the widget, then Design.');

  Gap := ScaleX(10);
  ColWidth := (DesignPage.SurfaceWidth - 2 * Gap) div DesignCount;
  ImgHeight := ColWidth * 104 div 192;
  for I := 0 to DesignCount - 1 do
  begin
    ExtractTemporaryFile('design-' + DesignIds[I] + '.bmp');
    Image := TBitmapImage.Create(DesignPage);
    Image.Parent := DesignPage.Surface;
    Image.SetBounds(I * (ColWidth + Gap), ScaleY(8), ColWidth, ImgHeight);
    Image.Stretch := True;
    Image.Bitmap.LoadFromFile(ExpandConstant('{tmp}\design-' + DesignIds[I] + '.bmp'));
    Image.Tag := I;
    Image.OnClick := @DesignImageClick;

    DesignRadios[I] := TNewRadioButton.Create(DesignPage);
    DesignRadios[I].Parent := DesignPage.Surface;
    DesignRadios[I].SetBounds(I * (ColWidth + Gap), Image.Top + ImgHeight + ScaleY(8), ColWidth, ScaleY(20));
    DesignRadios[I].Caption := Labels[I];
    DesignRadios[I].Checked := DesignIds[I] = Previous;
  end;
end;

procedure SearchClick(Sender: TObject);
var
  ResultCode: Integer;
  OutFile, Name: String;
  Lines: TArrayOfString;
begin
  OutFile := ExpandConstant('{tmp}\watch.txt');
  DeleteFile(OutFile);
  SearchButton.Enabled := False;
  WizardForm.NextButton.Enabled := False;
  WatchStatus.Caption := 'Searching for up to 20 seconds. Keep the watch close...';

  Name := '';
  if Exec(AppExe, '--find-watch "' + OutFile + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and
     (ResultCode = 0) and LoadStringsFromFile(OutFile, Lines) and (GetArrayLength(Lines) > 0) then
  begin
    Name := Trim(Lines[0]);
    if (Length(Name) > 0) and (Name[1] = #$FEFF) then
      Delete(Name, 1, 1);
  end;

  if Name <> '' then
  begin
    Exec(AppExe, '--configure --name "' + Name + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    WatchStatus.Caption := 'Found "' + Name + '". The widget will connect to this watch.';
  end
  else
    WatchStatus.Caption := 'No watch found. Check that Broadcast Heart Rate is on, then search again.';

  SearchButton.Enabled := True;
  WizardForm.NextButton.Enabled := True;
end;

procedure CreateWatchPage;
var
  Steps: TNewStaticText;
begin
  WatchPage := CreateCustomPage(wpInfoAfter, 'Connect your watch',
    'Turn on heart-rate broadcast, then let setup find the watch. You can skip this step.');

  Steps := TNewStaticText.Create(WatchPage);
  Steps.Parent := WatchPage.Surface;
  Steps.AutoSize := False;
  Steps.WordWrap := True;
  Steps.SetBounds(0, 0, WatchPage.SurfaceWidth, ScaleY(96));
  Steps.Caption :=
    '1.  On the watch, hold MENU.' + #13#10 +
    '2.  Open Health & Wellness.' + #13#10 +
    '3.  Open Wrist Heart Rate.' + #13#10 +
    '4.  Turn on Broadcast Heart Rate.' + #13#10 +
    '5.  Click Search for watch.';

  SearchButton := TNewButton.Create(WatchPage);
  SearchButton.Parent := WatchPage.Surface;
  SearchButton.SetBounds(0, Steps.Top + Steps.Height + ScaleY(8), ScaleX(140), ScaleY(26));
  SearchButton.Caption := 'Search for watch';
  SearchButton.OnClick := @SearchClick;

  WatchStatus := TNewStaticText.Create(WatchPage);
  WatchStatus.Parent := WatchPage.Surface;
  WatchStatus.AutoSize := False;
  WatchStatus.WordWrap := True;
  WatchStatus.SetBounds(0, SearchButton.Top + SearchButton.Height + ScaleY(12), WatchPage.SurfaceWidth, ScaleY(40));
  WatchStatus.Caption := 'Other watches and chest straps that broadcast heart rate work too.';
end;

procedure InitializeWizard;
begin
  CreateDesignPage;
  CreateWatchPage;
end;

procedure RegisterPreviousData(PreviousDataKey: Integer);
begin
  SetPreviousData(PreviousDataKey, 'Design', SelectedDesign);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if CurStep = ssPostInstall then
    Exec(AppExe, '--configure --theme ' + SelectedDesign, '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;
