Unicode true
!include "MUI2.nsh"
!define APP "MedicalStore Uji Rust"
Name "${APP}"
OutFile "MedicalStore-Rust-Uji-Setup-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\MedicalStoreRust"
RequestExecutionLevel user
VIProductVersion "0.1.0.0"
VIAddVersionKey "ProductName" "${APP}"
VIAddVersionKey "FileDescription" "${APP} Setup"
VIAddVersionKey "FileVersion" "0.1.0"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Indonesian"

Section
  SetOutPath "$INSTDIR"
  File "target\release\medicalstore.exe"
  CreateShortcut "$SMPROGRAMS\${APP}.lnk" "$INSTDIR\medicalstore.exe"
  WriteUninstaller "$INSTDIR\uninstall.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MedicalStoreRust" "DisplayName" "${APP}"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MedicalStoreRust" "UninstallString" '"$INSTDIR\uninstall.exe"'
SectionEnd

Section Uninstall
  Delete "$SMPROGRAMS\${APP}.lnk"
  Delete "$INSTDIR\medicalstore.exe"
  Delete "$INSTDIR\uninstall.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MedicalStoreRust"
SectionEnd
