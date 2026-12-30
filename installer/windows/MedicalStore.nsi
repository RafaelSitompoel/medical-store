; Dibangun dengan: makensis /DVERSION=1.0.0 /DPUBLISH=<folder> /DOUTFILE=<exe> /DFILELIST=<uninstall-files.nsh> MedicalStore.nsi
Unicode true
!include "MUI2.nsh"
!include "nsDialogs.nsh"
!include "x64.nsh"
!include "FileFunc.nsh"

!define APP "MedicalStore"
!define UNKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\MedicalStore"

Name "${APP}"
OutFile "${OUTFILE}"
InstallDir "$PROGRAMFILES64\MedicalStore"
RequestExecutionLevel admin
SetCompressor /SOLID lzma

VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "MedicalStore"
VIAddVersionKey "CompanyName" "SehatKita"
VIAddVersionKey "FileDescription" "MedicalStore Setup"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "SehatKita"

!define MUI_ICON "..\..\branding\application.ico"
!define MUI_UNICON "..\..\branding\application.ico"
!define MUI_FINISHPAGE_RUN
!define MUI_FINISHPAGE_RUN_TEXT "Jalankan MedicalStore"
!define MUI_FINISHPAGE_RUN_FUNCTION LaunchApp

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
UninstPage custom un.ChoicePage un.ChoiceLeave
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Indonesian"

Var RemoveData
Var RadioAll

; Dijalankan lewat Explorer agar aplikasi tidak berjalan sebagai administrator
Function LaunchApp
  Exec '"$WINDIR\explorer.exe" "$INSTDIR\MedicalStore.exe"'
FunctionEnd

!macro CloseApp
  nsExec::Exec 'taskkill /IM MedicalStore.exe'
  Pop $0
  ${If} $0 == 0
    Sleep 3000
    nsExec::Exec 'taskkill /F /IM MedicalStore.exe'
    Pop $0
    Sleep 500
  ${EndIf}
!macroend

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "MedicalStore membutuhkan Windows 64-bit." /SD IDOK
    Abort
  ${EndIf}
  SetRegView 64
  ReadRegStr $0 HKLM "${UNKEY}" "InstallLocation"
  ${If} $0 != ""
    StrCpy $INSTDIR $0
  ${EndIf}
FunctionEnd

Section "Install"
  SetRegView 64
  SetShellVarContext all
  !insertmacro CloseApp
  SetOutPath "$INSTDIR"
  File /r "${PUBLISH}\*.*"
  WriteUninstaller "$INSTDIR\Uninstall MedicalStore.exe"

  ; Folder data di ProgramData, dapat ditulis oleh pengguna biasa
  CreateDirectory "$APPDATA\MedicalStore"
  nsExec::ExecToLog 'icacls "$APPDATA\MedicalStore" /grant *S-1-5-32-545:(OI)(CI)M /T /C /Q'
  Pop $0

  CreateShortcut "$DESKTOP\MedicalStore.lnk" "$INSTDIR\MedicalStore.exe" "" "$INSTDIR\MedicalStore.exe" 0
  CreateDirectory "$SMPROGRAMS\MedicalStore"
  CreateShortcut "$SMPROGRAMS\MedicalStore\MedicalStore.lnk" "$INSTDIR\MedicalStore.exe" "" "$INSTDIR\MedicalStore.exe" 0
  CreateShortcut "$SMPROGRAMS\MedicalStore\Uninstall MedicalStore.lnk" "$INSTDIR\Uninstall MedicalStore.exe"

  WriteRegStr HKLM "${UNKEY}" "DisplayName" "MedicalStore"
  WriteRegStr HKLM "${UNKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKLM "${UNKEY}" "Publisher" "SehatKita"
  WriteRegStr HKLM "${UNKEY}" "DisplayIcon" "$INSTDIR\MedicalStore.exe"
  WriteRegStr HKLM "${UNKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${UNKEY}" "UninstallString" '"$INSTDIR\Uninstall MedicalStore.exe"'
  WriteRegStr HKLM "${UNKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall MedicalStore.exe" /S'
  WriteRegDWORD HKLM "${UNKEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNKEY}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  IntFmt $0 "0x%08X" $0
  WriteRegDWORD HKLM "${UNKEY}" "EstimatedSize" "$0"

  ; dipakai pembaruan otomatis
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/RELAUNCH" $1
  ${IfNot} ${Errors}
    Call LaunchApp
  ${EndIf}
SectionEnd

; /S mempertahankan data; /S /ALL menghapus semuanya
Function un.onInit
  SetRegView 64
  StrCpy $RemoveData "0"
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/ALL" $1
  ${IfNot} ${Errors}
    StrCpy $RemoveData "1"
  ${EndIf}
FunctionEnd

Function un.ChoicePage
  !insertmacro MUI_HEADER_TEXT "Pilihan uninstall" "Tentukan apa yang dihapus."
  nsDialogs::Create 1018
  Pop $0
  ${NSD_CreateRadioButton} 0 10u 100% 12u "Uninstall Application — hapus program, data tetap disimpan"
  Pop $1
  ${NSD_Check} $1
  ${NSD_CreateRadioButton} 0 30u 100% 12u "Uninstall Everything — hapus program, database, cache, dan pengaturan"
  Pop $RadioAll
  nsDialogs::Show
FunctionEnd

Function un.ChoiceLeave
  StrCpy $RemoveData "0"
  ${NSD_GetState} $RadioAll $0
  ${If} $0 == ${BST_CHECKED}
    MessageBox MB_YESNO|MB_ICONEXCLAMATION|MB_DEFBUTTON2 "Seluruh data MedicalStore (pesanan, keranjang, pengaturan) akan dihapus permanen. Lanjutkan?" IDYES +2
    Abort
    StrCpy $RemoveData "1"
  ${EndIf}
FunctionEnd

Section "Uninstall"
  SetRegView 64
  SetShellVarContext all
  !insertmacro CloseApp
  ; hanya file yang dipasang installer yang dihapus
  !include "${FILELIST}"
  Delete "$INSTDIR\Uninstall MedicalStore.exe"
  RMDir "$INSTDIR"
  Delete "$DESKTOP\MedicalStore.lnk"
  Delete "$SMPROGRAMS\MedicalStore\MedicalStore.lnk"
  Delete "$SMPROGRAMS\MedicalStore\Uninstall MedicalStore.lnk"
  RMDir "$SMPROGRAMS\MedicalStore"
  DeleteRegKey HKLM "${UNKEY}"
  ${If} $RemoveData == "1"
    RMDir /r "$APPDATA\MedicalStore"
  ${EndIf}
SectionEnd
