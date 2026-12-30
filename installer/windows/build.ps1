$ErrorActionPreference = 'Stop'
$version = (Get-Content "$PSScriptRoot\..\..\VERSION").Trim()
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
$publish = "$root\out\win-x64"
dotnet publish "$root\desktop\MedicalStore.App" -c Release -r win-x64 --self-contained true -o $publish
if ($LASTEXITCODE) { throw 'publish gagal' }
New-Item -ItemType Directory -Force "$root\out\release" | Out-Null

# daftar file untuk uninstaller: file dulu, lalu folder dari yang terdalam
$lines = @(Get-ChildItem $publish -Recurse -File | ForEach-Object { 'Delete "$INSTDIR\' + $_.FullName.Substring($publish.Length + 1) + '"' })
$lines += @(Get-ChildItem $publish -Recurse -Directory | Sort-Object { $_.FullName.Length } -Descending | ForEach-Object { 'RMDir "$INSTDIR\' + $_.FullName.Substring($publish.Length + 1) + '"' })
$list = "$root\out\uninstall-files.nsh"
$lines | Set-Content -Encoding utf8 $list

$makensis = "${env:ProgramFiles(x86)}\NSIS\makensis.exe"
if (-not (Test-Path $makensis)) { choco install nsis -y --no-progress }
& $makensis "/DVERSION=$version" "/DPUBLISH=$publish" "/DFILELIST=$list" "/DOUTFILE=$root\out\release\MedicalStore-Setup-x64.exe" "$PSScriptRoot\MedicalStore.nsi"
if ($LASTEXITCODE) { throw 'makensis gagal' }
Compress-Archive -Path "$publish\*" -DestinationPath "$root\out\release\MedicalStore-Portable-x64.zip" -Force
