# Uji instalasi nyata di Windows: install, jalankan, update, uninstall, install ulang.
$ErrorActionPreference = 'Stop'
$env:CI = 'true'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
$setup = "$root\out\release\MedicalStore-Setup-x64.exe"
$version = (Get-Content "$root\VERSION").Trim()
$dir = "$env:ProgramFiles\MedicalStore"
$exe = "$dir\MedicalStore.exe"
$data = "$env:ProgramData\MedicalStore"
$key = 'HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MedicalStore'
$desktop = "$env:PUBLIC\Desktop\MedicalStore.lnk"
$menu = "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\MedicalStore\MedicalStore.lnk"

function Check($ok, $name) { if (-not $ok) { throw "GAGAL: $name" }; Write-Host "LULUS $name" }
function Run($file, $arguments) {
  $p = Start-Process $file -ArgumentList $arguments -PassThru
  if (-not $p.WaitForExit(180000)) { $p.Kill(); throw "Waktu habis: $file $arguments" }
  Check ($p.ExitCode -eq 0) "$(Split-Path $file -Leaf) $arguments (exit $($p.ExitCode))"
}
function Orders { [int](Get-Content "$data\smoke.txt") }
function Uninstall($arguments) {
  Run "$dir\Uninstall MedicalStore.exe" $arguments
  # uninstaller NSIS menyalin diri ke TEMP lalu lanjut di proses lain
  for ($i = 0; $i -lt 60 -and ((Test-Path $dir) -or (Test-Path $key)); $i++) { Start-Sleep 1 }
  Check (-not (Test-Path $dir)) 'folder program terhapus'
  Check (-not (Test-Path $key)) 'entri Installed Apps terhapus'
  Check (-not (Test-Path $desktop) -and -not (Test-Path $menu)) 'shortcut terhapus'
}

Run $setup '/S'
Check (Test-Path $exe) 'terpasang di Program Files'
Check (Test-Path "$dir\Uninstall MedicalStore.exe") 'uninstaller ada'
Check (Test-Path $desktop) 'shortcut Desktop'
Check (Test-Path $menu) 'shortcut Start Menu'
Check ((Get-ItemProperty $key).DisplayVersion -eq $version) 'terdaftar di Installed Apps'
Add-Type -AssemblyName System.Drawing
Check ($null -ne [System.Drawing.Icon]::ExtractAssociatedIcon($exe)) 'EXE memiliki ikon'
Check ((icacls $data) -match 'BUILTIN\\Users:.*\(M\)') 'pengguna biasa bisa menulis data'
Run $exe '--smoke'
Check (Test-Path "$data\medicalstore.db") 'database di ProgramData'
Check (-not (Test-Path "$dir\medicalstore.db")) 'tidak ada database di Program Files'
Run $exe '--ui-check'
Run $exe '--smoke'
Check ((Orders) -eq 2) 'data bertahan setelah aplikasi dibuka ulang'
Run $setup '/S'
Run $exe '--smoke'
Check ((Orders) -eq 3) 'update mempertahankan data'
# jalur pembaruan otomatis: pasang diam-diam lalu aplikasi dibuka kembali
Run $setup '/S /RELAUNCH'
for ($i = 0; $i -lt 30 -and -not (Get-Process MedicalStore -ErrorAction SilentlyContinue); $i++) { Start-Sleep 1 }
Check ($null -ne (Get-Process MedicalStore -ErrorAction SilentlyContinue)) 'aplikasi dibuka kembali setelah update'
Get-Process MedicalStore | Stop-Process -Force; Start-Sleep 2
Run $exe '--smoke'
Check ((Orders) -eq 4) 'database aman setelah update'
Uninstall '/S'
Check (Test-Path "$data\medicalstore.db") 'Uninstall Application mempertahankan data'
Run $setup '/S'
Run $exe '--smoke'
Check ((Orders) -eq 5) 'install ulang membaca data lama'
Uninstall '/S /ALL'
Check (-not (Test-Path $data)) 'Uninstall Everything menghapus data'
Run $setup '/S'
Check (Test-Path $exe) 'install bersih setelah hapus total'
Uninstall '/S /ALL'
