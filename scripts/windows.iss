#ifndef PackageRoot
  #error Missing release package
#endif
#ifndef AppVer
  #error Missing version
#endif

[Setup]
AppId=UmiLink.Desktop
AppName=Umi Link
AppVersion={#AppVer}
AppVerName=Umi Link {#AppVer}
AppPublisher=Umi
AppPublisherURL=https://github.com/TDUmii/UmiLink
AppSupportURL=https://github.com/TDUmii/UmiLink/issues
AppUpdatesURL=https://github.com/TDUmii/UmiLink/releases/latest
VersionInfoVersion={#AppVer}.0
VersionInfoDescription=Umi Link Setup
VersionInfoProductName=Umi Link
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
AppMutex=Local\UmiLink.Main.v1
SetupMutex=Local\UmiLink.Setup.v1
CloseApplications=no
RestartApplications=no
DefaultDirName={localappdata}\Programs\Umi Link
DisableDirPage=no
DisableProgramGroupPage=yes
DisableWelcomePage=yes
DisableReadyPage=yes
DisableStartupPrompt=yes
AllowUNCPath=no
AllowRootDirectory=no
UsePreviousAppDir=yes
DirExistsWarning=no
UninstallDisplayName=Umi Link
UninstallDisplayIcon={app}\UmiLink.exe
UninstallFilesDir={app}\Uninstall
SetupIconFile={#PackageRoot}\UmiLink.ico
OutputBaseFilename=UmiLink-{#AppVer}-Setup-x64
WizardStyle=modern
Compression=zip/1
SolidCompression=no
DiskSpanning=no
ChangesAssociations=no
ShowLanguageDialog=no

[Languages]
Name: "vi"; MessagesFile: "compiler:Default.isl"

[LangOptions]
LanguageName=Tiếng Việt
LanguageID=$042a
DialogFontName=Segoe UI
DialogFontSize=10

[Messages]
SetupAppTitle=Cài đặt
SetupWindowTitle=Cài đặt %1
UninstallAppTitle=Gỡ cài đặt
UninstallAppFullTitle=Gỡ cài đặt %1
SetupAppRunningError=%1 đang chạy. Chọn Thoát ở biểu tượng Umi Link trên khay hệ thống rồi bấm OK để tiếp tục.
UninstallAppRunningError=Hãy thoát %1 ở khay hệ thống trước khi gỡ cài đặt.
ExitSetupTitle=Dừng cài đặt
ExitSetupMessage=Bạn muốn dừng cài đặt Umi Link?
ButtonBack=< &Quay lại
ButtonNext=&Tiếp tục >
ButtonInstall=&Cài đặt
ButtonCancel=Hủy
ButtonYes=&Có
ButtonNo=&Không
ButtonFinish=&Hoàn tất
ButtonBrowse=&Chọn…
ButtonWizardBrowse=C&họn…
ButtonNewFolder=Tạo &thư mục
BrowseDialogTitle=Chọn thư mục
BrowseDialogLabel=Chọn nơi cài Umi Link rồi bấm OK.
WizardSelectDir=Thư mục cài đặt
SelectDirDesc=Bạn muốn cài [name] ở đâu?
SelectDirLabel3=[name] sẽ được cài cho tài khoản Windows này.
SelectDirBrowseLabel=Khi nâng cấp từ bản ZIP, hãy chọn thư mục đang chứa UmiLink.exe. Các thiết bị đã ghép vẫn được giữ.
DiskSpaceGBLabel=Cần ít nhất [gb] GB trống.
DiskSpaceMBLabel=Cần ít nhất [mb] MB trống.
WizardSelectTasks=Tùy chọn cài đặt
SelectTasksDesc=Lối tắt
SelectTasksLabel2=Bạn luôn có thể mở [name] từ menu Bắt đầu.
WizardPreparing=Chuẩn bị cài đặt
WizardInstalling=Đang cài đặt
InstallingLabel=Đang cài [name] trên máy tính.
FinishedHeadingLabel=Đã cài [name]
FinishedLabel=Bạn có thể mở Umi Link từ menu Bắt đầu và kiểm tra bản mới ngay trong ứng dụng.
FinishedLabelNoIcons=Đã cài [name] trên máy tính.
ClickFinish=Bấm Hoàn tất để đóng cửa sổ.
ConfirmUninstall=Gỡ %1 khỏi máy tính? Cài đặt cá nhân và dữ liệu ghép đôi sẽ được giữ lại.
WizardUninstalling=Đang gỡ cài đặt
UninstalledAll=Đã gỡ %1 khỏi máy tính.
UninstalledMost=Đã gỡ %1. Một số tệp vẫn còn trong thư mục cài đặt.

[Tasks]
Name: "desktopicon"; Description: "Tạo lối tắt trên màn hình nền"; Flags: checkedonce

[Files]
Source: "{#PackageRoot}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{userprograms}\Umi Link"; Filename: "{app}\UmiLink.exe"; Parameters: "--show"; WorkingDir: "{app}"
Name: "{userdesktop}\Umi Link"; Filename: "{app}\UmiLink.exe"; Parameters: "--show"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\UmiLink.exe"; Parameters: "--show"; WorkingDir: "{app}"; Description: "Mở Umi Link"; Flags: nowait postinstall skipifsilent runasoriginaluser

[Code]
function HasEntries(const Directory: String): Boolean;
var
  Entry: TFindRec;
begin
  Result := False;
  if FindFirst(AddBackslash(Directory) + '*', Entry) then begin
    try
      repeat
        if (Entry.Name <> '.') and (Entry.Name <> '..') then begin
          Result := True;
          Break;
        end;
      until not FindNext(Entry);
    finally
      FindClose(Entry);
    end;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Target: String;
  MS, LS: Cardinal;
begin
  Result := '';
  Target := ExpandConstant('{app}\UmiLink.exe');
  if CheckForMutexes('Local\UmiLink.Main.v1') then
    Result := 'Hãy thoát Umi Link ở khay hệ thống trước khi cài.'
  else if (not FileExists(Target)) and HasEntries(ExpandConstant('{app}')) then
    Result := 'Thư mục này đã có dữ liệu. Hãy chọn một thư mục trống hoặc thư mục đang chứa UmiLink.exe.'
  else if FileExists(Target) then begin
    if not GetVersionNumbers(Target, MS, LS) then
      Result := 'Không nhận diện được phiên bản đang có. Hãy chọn thư mục khác.'
    else if (MS > {#MajorMinor}) or ((MS = {#MajorMinor}) and (LS > {#PatchRevision})) then
      Result := 'Máy đã có bản mới hơn. Hãy dùng mục Cập nhật trong Umi Link.'
  end;
end;
