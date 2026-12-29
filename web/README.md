# SehatKita — Toko Obat & Alat Kesehatan (Siantar)

## Menjalankan
Butuh Node.js 20.19+ atau 22.12+.

    npm install
    npm run dev        # buka http://localhost:5173

Produksi lokal: `npm run build` lalu `npm run preview` (http://localhost:4173).
Jangan membuka `index.html` langsung dengan klik ganda.
`npm install` perlu internet sekali; setelah itu website tidak memanggil server luar.

## Halaman Download (/download)
Hanya installer yang ada di manifest yang ditampilkan. Workflow GitHub mengisinya otomatis. Manual:

    node tools/add-release.mjs win-setup path/MedicalStore-Setup-x64.exe 1.0.0

Id: win-setup, win-portable, linux-appimage, linux-deb, linux-rpm, mac-x64, mac-arm64.
Lalu `npm run build`. Ikon aplikasi ada di folder `branding/` (SVG, PNG, ICO, ICNS).
Uji: `python tests/download.py`.

## Sebelum dipakai berjualan
- **Harga, stok, dan daftar produk hanyalah contoh.** Ubah di `src/data/seed.js`.
  Data ditulis ke browser saat pertama dibuka; setelah mengubahnya, hapus database
  `toko-obat` (DevTools > Application > IndexedDB) lalu refresh.
- **Nama toko "SehatKita" adalah nama sementara.** Ubah di `src/config.js`, `index.html`,
  `src/router.js`, `src/views/About.vue`, dan label gambar di `tools/render.py`.
- Isi alamat, telepon, email, jam, media sosial di `src/config.js`.
  Tombol "Ubah info toko" di footer hanya mengubah tampilan di browser itu sendiri.
- Artikel blog dan deskripsi produk sebaiknya ditinjau apoteker.
- Gambar produk adalah render 3D ilustrasi, bukan foto barang asli.

## Keterbatasan (karena tanpa backend)
- Pesanan, pesan kontak, dan newsletter tersimpan **hanya di browser pengunjung**;
  toko tidak menerimanya otomatis, dan stok tidak tersinkron antarperangkat.
- Tidak ada login dan pembayaran online. "Account" adalah profil lokal.
- Verifikasi resep dilakukan apoteker di toko; produk resep tidak bisa dipesan.

Untuk berjualan online sungguhan diperlukan server. Set `VITE_API_URL` di `.env.local`;
`src/services/api.js` akan memakai REST API itu (endpoint mengikuti `src/services/localApi.js`;
server harus memvalidasi ulang harga dan stok). Server perlu mengizinkan SPA fallback.

## Pengujian
    pip install playwright && playwright install chromium
    npm run build && npm run preview
    python tests/e2e.py      # di terminal lain

## Render ulang gambar (opsional)
    pip install bpy pillow
    python tools/render.py
Script memakai font DejaVu (lokasi Linux); sesuaikan variabel `FONT` di Windows/Mac.
