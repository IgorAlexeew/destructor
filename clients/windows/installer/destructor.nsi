Unicode true
RequestExecutionLevel user
ManifestDPIAware true
ManifestSupportedOS all
AllowSkipFiles off
SetCompressor /SOLID lzma
!include "MUI2.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
!include "FileFunc.nsh"
!include "WordFunc.nsh"
!include "${REMOVE_LIST}"

!define PRODUCT "$LOCALAPPDATA\Programs\Destructor"
!define EXE "$INSTDIR\app\Destructor.exe"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Lucerna.Destructor"
!define RUN_KEY "Software\Microsoft\Windows\CurrentVersion\Run"
!define CALLBACK_KEY "Software\Classes\ru.lucerna-studio.destructor"
!define WEBVIEW_KEY "Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}"

Name "Destructor"
OutFile "${OUTPUT}"
InstallDir "${PRODUCT}"
BrandingText "Destructor  ${VERSION}"
VIProductVersion "${VERSION}"
VIAddVersionKey "ProductName" "Destructor"
VIAddVersionKey "FileDescription" "Установка Destructor для Windows x64"
VIAddVersionKey "CompanyName" "Lucerna"
VIAddVersionKey "LegalCopyright" "Destructor"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "ProductVersion" "${VERSION}"

!define MUI_ICON "..\Destructor.ico"
!define MUI_UNICON "..\Destructor.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "wizard.bmp"
!define MUI_WELCOMEFINISHPAGE_BITMAP_STRETCH "AspectFitHeight"
!define MUI_WELCOMEPAGE_TITLE "Установка Destructor"
!define MUI_WELCOMEPAGE_TEXT "Destructor установится для твоей учётной записи Windows. Если приложение уже установлено, новая версия заменит его. Задачи, вход и настройка автозапуска сохранятся.$\r$\n$\r$\nЕсли Destructor открыт, нажми правой кнопкой на его значок в трее и выбери «Выйти из приложения»."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "Destructor установлен"
!define MUI_FINISHPAGE_TEXT "Чтобы открыть задачи, задержи курсор на оранжевой полоске посередине правого края экрана.$\r$\n$\r$\nДля автозапуска нажми правой кнопкой на значок в трее и выбери «Запускать при входе в Windows»."
!define MUI_FINISHPAGE_RUN "${EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "Открыть Destructor"
!insertmacro MUI_PAGE_FINISH
!define MUI_UNCONFIRMPAGE_TEXT_TOP "Удалить приложение и его автозапуск? Задачи на сервере и локальный профиль сохранятся. Чтобы удалить сохранённую сессию, выйди из аккаунта в Destructor перед удалением."
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Russian"

Var stage
Var previous
Var updateEvent
Var handedOff
Var restartArgs
Var retries

!macro Initialize
  SetShellVarContext current
  SetRegView 64
  StrCpy $INSTDIR "${PRODUCT}"
  System::Call 'kernel32::CreateMutexW(p 0, i 0, w "Local\Lucerna.Destructor.Setup") p .r0 ?e'
  Pop $1
  ${If} $0 == 0
  ${OrIf} $1 == 183
    MessageBox MB_ICONSTOP "Установка или удаление Destructor уже выполняется." /SD IDOK
    Abort
  ${EndIf}
!macroend

Function .onInit
  ${IfNot} ${RunningX64}
  ${OrIfNot} ${AtLeastWin10}
    MessageBox MB_ICONSTOP "Нужна 64-разрядная Windows 10 или 11." /SD IDOK
    Abort
  ${EndIf}
  !insertmacro Initialize
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/UPDATE=" $1
  ${IfNot} ${Errors}
    SetSilent silent
    StrLen $2 $1
    ${If} $2 != 32
    ${OrIfNot} ${FileExists} "${EXE}"
      Abort
    ${EndIf}
    System::Call 'kernel32::OpenEventW(i 2, i 0, w "Local\Lucerna.Destructor.Update.$1") p .r0'
    ${If} $0 == 0
      Abort
    ${EndIf}
    StrCpy $updateEvent $0
    ${GetParameters} $0
    ClearErrors
    ${GetOptions} $0 "/TRAY" $1
    ${IfNot} ${Errors}
      StrCpy $restartArgs " --tray"
    ${EndIf}
    ClearErrors
  ${EndIf}

  ReadRegStr $0 HKCU "${UNINSTALL_KEY}" "DisplayVersion"
  ${If} $0 != ""
  ${AndIf} ${FileExists} "${EXE}"
    ${VersionCompare} "$0" "${VERSION}" $1
    ${If} $1 == 1
      MessageBox MB_ICONSTOP "Уже установлена более новая версия Destructor." /SD IDOK
      Abort
    ${EndIf}
    ${If} $updateEvent != ""
    ${AndIf} $1 == 0
      Abort
    ${EndIf}
  ${EndIf}
FunctionEnd

Function un.onInit
  !insertmacro Initialize
FunctionEnd

; A running copy holds a lock on the executable. Never kill a user's process.
!macro RequireClosed
  IfFileExists "${EXE}" 0 closed
  retry:
    ClearErrors
    FileOpen $0 "${EXE}" a
    IfErrors busy
    FileClose $0
    Goto closed
  busy:
    ${If} $retries > 0
      IntOp $retries $retries - 1
      Sleep 200
      Goto retry
    ${EndIf}
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "Нажми правой кнопкой на значок Destructor в трее, выбери «Выйти из приложения» и повтори попытку." /SD IDCANCEL IDRETRY retry
    Abort
  closed:
!macroend

Function HasWebView
  SetRegView 32
  ReadRegStr $0 HKLM "${WEBVIEW_KEY}" "pv"
  ${If} $0 == ""
  ${OrIf} $0 == "0.0.0.0"
    ReadRegStr $0 HKCU "${WEBVIEW_KEY}" "pv"
  ${EndIf}
  SetRegView 64
  ${If} $0 == "0.0.0.0"
    StrCpy $0 ""
  ${EndIf}
FunctionEnd

Function EnsureWebView
  Call HasWebView
  ${If} $0 == ""
    MessageBox MB_OKCANCEL|MB_ICONINFORMATION "Для панели нужен Microsoft Edge WebView2 Runtime. Установить его с сервера Microsoft? Потребуется интернет." /SD IDOK IDCANCEL cancel
    InitPluginsDir
    File "/oname=$PLUGINSDIR\MicrosoftEdgeWebview2Setup.exe" "${WEBVIEW}"
    ExecWait '"$PLUGINSDIR\MicrosoftEdgeWebview2Setup.exe" /silent /install' $1
    Call HasWebView
    ${If} $0 == ""
      MessageBox MB_ICONSTOP "Установить WebView2 не удалось. Проверь подключение к интернету и повтори установку." /SD IDOK
      cancel:
      Abort
    ${EndIf}
  ${EndIf}
FunctionEnd

Section "Destructor"
  ${If} ${FileExists} "$INSTDIR\app\*.*"
  ${AndIfNot} ${FileExists} "$INSTDIR\app\Uninstall.exe"
    MessageBox MB_ICONSTOP 'В папке "$INSTDIR\app" есть файлы, но отсутствует программа удаления Destructor. Перемести эту папку в другое место и повтори установку.' /SD IDOK
    Abort
  ${EndIf}
  Call EnsureWebView
  CreateDirectory "$INSTDIR"
  ClearErrors
  GetTempFileName $stage "$INSTDIR"
  IfErrors failed
  Delete "$stage"
  IfErrors failed
  SetOutPath "$stage"
  IfErrors failed
  File /r /x "*.pdb" "${PUBLISH}\*"
  WriteUninstaller "$stage\Uninstall.exe"
  IfErrors failed
  SetOutPath "$INSTDIR"
  ; Until this signal, an in-app update may fail without closing the user's window.
  ${If} $updateEvent != ""
    StrCpy $0 $updateEvent
    System::Call 'kernel32::SetEvent(p r0) i .r1'
    System::Call 'kernel32::CloseHandle(p r0)'
    ${If} $1 == 0
      Goto failed
    ${EndIf}
    StrCpy $handedOff 1
    StrCpy $retries 75
  ${EndIf}
  !insertmacro RequireClosed
  ; Switch only after extraction succeeds, keeping the previous version for recovery.
  IfFileExists "$INSTDIR\app\*.*" 0 activate
  IfFileExists "$INSTDIR\app\Uninstall.exe" 0 failed
  GetTempFileName $previous "$INSTDIR"
  IfErrors failed
  Delete "$previous"
  Rename "$INSTDIR\app" "$previous"
  IfErrors failed
  activate:
  Rename "$stage" "$INSTDIR\app"
  IfErrors restore
  StrCpy $stage ""
  ClearErrors
  SetOutPath "$INSTDIR\app"
  CreateShortcut "$SMPROGRAMS\Destructor.lnk" "${EXE}" "" "${EXE}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayName" "Destructor"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "Publisher" "Lucerna"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayIcon" "${EXE}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "InstallLocation" "$INSTDIR\app"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\app\Uninstall.exe"'
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1
  ${If} ${Errors}
    MessageBox MB_ICONEXCLAMATION 'Файлы установлены, но не удалось добавить ярлык или запись удаления. Повтори установку или открой "$INSTDIR\app\Uninstall.exe" для удаления.' /SD IDOK
    SetErrorLevel 3
  ${EndIf}
  ${If} $previous != ""
    !insertmacro RemoveApp "$previous"
  ${EndIf}
  Goto done
  restore:
    ${If} $previous != ""
      Rename "$previous" "$INSTDIR\app"
    ${EndIf}
  failed:
    MessageBox MB_ICONSTOP "Не удалось установить Destructor. Проверь доступ к папке приложения и свободное место." /SD IDOK
    Abort
  done:
SectionEnd

Function .onInstSuccess
  ${If} $handedOff == 1
    Exec '"${EXE}"$restartArgs'
  ${EndIf}
FunctionEnd

Function .onInstFailed
  SetOutPath "$TEMP"
  ${If} $stage != ""
    !insertmacro RemoveApp "$stage"
  ${EndIf}
  ${If} $handedOff == 1
  ${AndIf} ${FileExists} "${EXE}"
    MessageBox MB_ICONEXCLAMATION "Не удалось заменить Destructor. Открываю прежнюю версию." /SD IDOK
    Exec '"${EXE}"$restartArgs'
  ${EndIf}
FunctionEnd

Section "Uninstall"
  !insertmacro RequireClosed
  SetOutPath "$TEMP"
  ReadRegStr $0 HKCU "${RUN_KEY}" "Destructor"
  ${If} $0 == '"${EXE}" --tray'
    DeleteRegValue HKCU "${RUN_KEY}" "Destructor"
  ${EndIf}
  ReadRegStr $0 HKCU "${CALLBACK_KEY}\shell\open\command" ""
  ${If} $0 == '"${EXE}" "%1"'
    DeleteRegKey HKCU "${CALLBACK_KEY}"
  ${EndIf}
  DeleteRegKey HKCU "${UNINSTALL_KEY}"
  Delete "$SMPROGRAMS\Destructor.lnk"
  !insertmacro RemoveApp "$INSTDIR\app"
  RMDir "$INSTDIR"
SectionEnd
