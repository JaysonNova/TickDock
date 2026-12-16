Unicode true
RequestExecutionLevel user
!include "MUI2.nsh"
!include "LogicLib.nsh"
!define UninstallKey "Software\Microsoft\Windows\CurrentVersion\Uninstall\TickDock"
Name "TickDock"
OutFile "..\dist\TickDock-${VERSION}-Setup.exe"
InstallDir "$LOCALAPPDATA\Programs\TickDock"
SetCompressor /SOLID lzma
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "TickDock"
VIAddVersionKey "CompanyName" "JaysonNova"
VIAddVersionKey "FileDescription" "TickDock Setup"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "JaysonNova"
!define MUI_ICON "..\tick.ico"
!define MUI_UNICON "..\tick.ico"
!define MUI_ABORTWARNING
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
        MessageBox MB_OK|MB_ICONEXCLAMATION "请先右键点击托盘图标退出 TickDock，再重试。" /SD IDOK
        SetErrorLevel 2
        Abort
    ${EndIf}
!macroend

Function .onInit
    !insertmacro RequireClosed
    SetRegView 32
    ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
    ${If} $0 < 528040
        MessageBox MB_OK|MB_ICONEXCLAMATION "请先安装 Microsoft .NET Framework 4.8 或更高版本。" /SD IDOK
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
    File "..\dist\TickDock.exe"
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    CreateShortCut "$SMPROGRAMS\TickDock.lnk" "$INSTDIR\TickDock.exe"
    WriteRegStr HKCU "${UninstallKey}" "DisplayName" "TickDock"
    WriteRegStr HKCU "${UninstallKey}" "Publisher" "JaysonNova"
    WriteRegStr HKCU "${UninstallKey}" "DisplayVersion" "${VERSION}"
    WriteRegStr HKCU "${UninstallKey}" "DisplayIcon" "$INSTDIR\TickDock.exe"
    WriteRegStr HKCU "${UninstallKey}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "${UninstallKey}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegStr HKCU "${UninstallKey}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
    WriteRegStr HKCU "${UninstallKey}" "URLInfoAbout" "https://github.com/JaysonNova/TickDock"
    WriteRegDWORD HKCU "${UninstallKey}" "NoModify" 1
    WriteRegDWORD HKCU "${UninstallKey}" "NoRepair" 1
SectionEnd

Section "Uninstall"
    SetOutPath "$TEMP"
    SetShellVarContext current
    Delete "$SMPROGRAMS\TickDock.lnk"
    Delete "$INSTDIR\TickDock.exe"
    Delete "$INSTDIR\Uninstall.exe"
    RMDir "$INSTDIR"
    DeleteRegKey HKCU "${UninstallKey}"
SectionEnd
