// Konfigurasi terpusat halaman Download.
// Daftar file yang SUDAH TERSEDIA ada di public/downloads/manifest.json
// (diisi oleh: node tools/add-release.mjs <id> <file> <versi>). Hanya file yang ada di sana yang ditampilkan.
export const MANIFEST_URL = import.meta.env?.BASE_URL ? import.meta.env.BASE_URL + 'downloads/manifest.json' : '/downloads/manifest.json'

export const PLATFORMS = [
  { os: 'Windows', note: 'Windows 10 dan 11 64-bit. Versi 32-bit tidak disediakan.', items: [
    { id: 'win-setup', label: 'Windows 64-bit Setup', format: '.exe', arch: 'x64' },
    { id: 'win-portable', label: 'Windows 64-bit Portable', format: '.zip', arch: 'x64' },
  ] },
  { os: 'Linux', note: 'Kecocokan tiap distribusi baru dinyatakan setelah diuji. Belum ada paket khusus Arch Linux.', items: [
    { id: 'linux-appimage', label: 'AppImage', format: '.AppImage', arch: 'x64' },
    { id: 'linux-deb', label: 'DEB — Ubuntu, Debian, Linux Mint', format: '.deb', arch: 'x64' },
    { id: 'linux-rpm', label: 'RPM — Fedora', format: '.rpm', arch: 'x64' },
  ] },
  { os: 'macOS', note: 'Pilih sesuai prosesor Mac Anda.', items: [
    { id: 'mac-x64', label: 'MacBook Intel', format: '.dmg', arch: 'x64' },
    { id: 'mac-arm64', label: 'MacBook Apple Silicon', format: '.dmg', arch: 'ARM64' },
  ] },
]
