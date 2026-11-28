Unicode true
RequestExecutionLevel user
!include MUI2.nsh
!include x64.nsh

; Build with NSIS 3 after dotnet publish PadFlow.csproj -c Release -o publish
!ifndef PAYLOAD
  !define PAYLOAD "../publish"
!endif
!ifndef OUTPUT
  !define OUTPUT "PadFlow-0.2.0-win-x64-Setup.exe"
!endif
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\PadFlow.User"
Name "PadFlow 0.2.0"
OutFile "${OUTPUT}"
InstallDir "$LOCALAPPDATA\Programs\PadFlow"
SetCompressor /SOLID lzma
VIProductVersion "0.2.0.0"
VIAddVersionKey "ProductName" "PadFlow"
VIAddVersionKey "ProductVersion" "0.2.0"
VIAddVersionKey "FileVersion" "0.2.0.0"
VIAddVersionKey "FileDescription" "PadFlow 安装程序"
VIAddVersionKey "LegalCopyright" "PadFlow contributors"
!define MUI_ICON "../Resources/tray.ico"
!define MUI_FINISHPAGE_RUN "$INSTDIR\app\PadFlow.exe"
!define MUI_FINISHPAGE_RUN_PARAMETERS "--settings"
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

; Older and portable builds use the same per-user instance mutex.
!macro CheckInstance
  checkRunning:
    nsExec::ExecToStack `"$SYSDIR\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -Command "$$m = $$null; if ([Threading.Mutex]::TryOpenExisting(('Local\PadFlow.Instance.' + [Security.Principal.WindowsIdentity]::GetCurrent().User.Value), [ref]$$m)) { exit 23 }"`
    Pop $0
    Pop $1
    StrCmp $0 23 0 doneChecking
    MessageBox MB_RETRYCANCEL|MB_ICONINFORMATION "请先右键系统托盘中的 PadFlow 并退出，然后点“重试”。" /SD IDCANCEL IDRETRY checkRunning
    Abort
  doneChecking:
!macroend

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_OK "此安装包需要 64 位 Windows。"
    Abort
  ${EndIf}
FunctionEnd

Function un.onInit
  !insertmacro CheckInstance
FunctionEnd

Section
  InitPluginsDir
  File /oname=$PLUGINSDIR\Stop-PadFlow.ps1 "Stop-PadFlow.ps1"
  nsExec::ExecToStack `"$SYSDIR\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\Stop-PadFlow.ps1" -InstallDir "$INSTDIR"`
  Pop $0
  Pop $1
  ${If} $0 != 0
    MessageBox MB_OK|MB_ICONSTOP "无法关闭正在运行的 PadFlow，安装已停止。" /SD IDOK
    SetErrorLevel 1
    Abort
  ${EndIf}
  SetOutPath "$INSTDIR\app"
  File "${PAYLOAD}\PadFlow.exe"
  File "${PAYLOAD}\PadFlow.dll"
  File "${PAYLOAD}\PadFlow.deps.json"
  File "${PAYLOAD}\PadFlow.runtimeconfig.json"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\PadFlow.lnk" "$INSTDIR\app\PadFlow.exe" "--settings"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayName" "PadFlow"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayVersion" "0.2.0"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\app\PadFlow.exe"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1
  IfSilent 0 +2
    Exec '"$INSTDIR\app\PadFlow.exe"'
SectionEnd

Section "Uninstall"
  ReadRegStr $0 HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "PadFlow"
  StrCmp $0 '"$INSTDIR\app\PadFlow.exe"' 0 +2
    DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "PadFlow"
  DeleteRegKey HKCU "${UNINSTALL_KEY}"
  Delete "$SMPROGRAMS\PadFlow.lnk"
  Delete "$INSTDIR\app\PadFlow.exe"
  Delete "$INSTDIR\app\PadFlow.dll"
  Delete "$INSTDIR\app\PadFlow.deps.json"
  Delete "$INSTDIR\app\PadFlow.runtimeconfig.json"
  RMDir "$INSTDIR\app"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
