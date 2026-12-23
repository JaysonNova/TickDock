Unicode true
RequestExecutionLevel user
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
!define Key "Software\Microsoft\Windows\CurrentVersion\Uninstall\TickDock.WinUI"
Name "TickDock WinUI"
OutFile "..\dist\TickDock-WinUI-${VERSION}-x64-Setup.exe"
InstallDir "$LOCALAPPDATA\Programs\TickDock.WinUI"
SetCompressor /SOLID lzma
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "TickDock WinUI"
VIAddVersionKey "FileDescription" "TickDock WinUI Setup"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "JaysonNova"
!define MUI_ICON "..\tick.ico"
!define MUI_UNICON "..\tick.ico"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\TickDock.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

!macro RequireClosed
    System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "Local\TickDock.UI") p.r0'
    ${If} $0 != 0
        System::Call 'kernel32::CloseHandle(p r0)'
        MessageBox MB_OK|MB_ICONEXCLAMATION "请先从托盘退出正在运行的 TickDock。" /SD IDOK
        SetErrorLevel 2
        Abort
    ${EndIf}
!macroend
Function .onInit
    !insertmacro RequireClosed
    ${IfNot} ${RunningX64}
    ${OrIfNot} ${AtLeastWin10}
        MessageBox MB_OK "需要 Windows 10 或更高版本的 64 位系统。" /SD IDOK
        SetErrorLevel 3
        Abort
    ${EndIf}
FunctionEnd
Function un.onInit
    !insertmacro RequireClosed
FunctionEnd
Section
    SetShellVarContext current
    SetOutPath "$INSTDIR"
    File /r "..\dist\app\*.*"
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    CreateShortcut "$SMPROGRAMS\TickDock WinUI.lnk" "$INSTDIR\TickDock.exe"
    WriteRegStr HKCU "${Key}" "DisplayName" "TickDock WinUI"
    WriteRegStr HKCU "${Key}" "DisplayVersion" "${VERSION}"
    WriteRegStr HKCU "${Key}" "DisplayIcon" "$INSTDIR\TickDock.exe"
    WriteRegStr HKCU "${Key}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "${Key}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegStr HKCU "${Key}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
    WriteRegDWORD HKCU "${Key}" "NoModify" 1
    WriteRegDWORD HKCU "${Key}" "NoRepair" 1
SectionEnd
Section "Uninstall"
    SetOutPath "$TEMP"
    SetShellVarContext current
    Delete "$SMPROGRAMS\TickDock WinUI.lnk"
    !include "..\dist\remove-winui.nsh"
    Delete "$INSTDIR\Uninstall.exe"
    RMDir "$INSTDIR"
    DeleteRegKey HKCU "${Key}"
SectionEnd
