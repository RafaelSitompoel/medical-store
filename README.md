# Medical Store

- `web/` — website Vue (lihat `web/README.md`)
- `desktop/` — aplikasi native C# / .NET 10 / Avalonia / SQLite
- `installer/` — NSIS (Windows), DEB/RPM/AppImage (Linux), DMG (macOS)
- `.github/workflows/build.yml` — build + uji di Windows, Linux, macOS

## Admin Panel

Buka lewat tombol **Admin** di aplikasi desktop. Saat pertama dibuka, buat akun Super Admin (tidak ada kata sandi bawaan; simpan baik-baik).
Obat diisi lewat **Products > Impor CSV** (unduh template dulu), stok lewat **Stock & Restock**.
Data berada di satu komputer; lakukan **Settings > Backup database** secara rutin.

## Mengambil installer
Halaman **Releases** untuk tiap installer. Alternatif: tab **Actions** > run terbaru yang hijau > **Artifacts**:
`Release` (semua installer) dan `website` (situs siap unggah, halaman Download sudah terisi).

## Catatan
- Harga, stok, dan produk adalah contoh (`web/src/data/seed.js`, disalin ke `desktop/MedicalStore.Core/products.json`).
- Tanpa sertifikat berbayar, Windows SmartScreen dan macOS Gatekeeper menampilkan peringatan.
- Linux AppImage: `chmod +x MedicalStore-x64.AppImage && ./MedicalStore-x64.AppImage`
  (butuh FUSE 2, atau tambahkan `--appimage-extract-and-run`; pustaka: fontconfig, libX11, libICE, libSM).
- DEB: `sudo apt install ./MedicalStore-x64.deb`, hapus: `sudo apt remove medicalstore`
- RPM: `sudo dnf install ./MedicalStore-x64.rpm`, hapus: `sudo dnf remove medicalstore`
- Data: Windows `C:\ProgramData\MedicalStore`, Linux `~/.local/share/MedicalStore`,
  macOS `~/Library/Application Support/MedicalStore`

## Versi dan pembaruan
Naikkan angka di `VERSION` dan isi `RELEASE_NOTES.md`, lalu push. Release baru beserta `update.json`
terbit setelah semua build dan uji lulus. Versi 1.0.0 belum punya pembaruan otomatis (pasang 1.1.0 manual sekali).

## Local API
`http://127.0.0.1:5180`, header `X-Api-Key` dari `api-token.txt` di folder data. Hanya loopback.

## Belum ada
Transaksi online, pembayaran, dan stok server: butuh server online dan akun penyedia pembayaran.
