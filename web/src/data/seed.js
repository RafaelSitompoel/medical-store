// CONTOH katalog awal. Harga & stok BUKAN data toko asli — ganti sebelum dipakai berjualan.
// Data ini hanya ditulis ke IndexedDB saat database pertama kali dibuat.
const p = (id, name, category, price, stock, featured, description, extra = {}) => ({
  id, name, category, price, stock, featured, description,
  image: `/images/${id}.webp`, requiresPrescription: false, order: 0, ...extra,
})

export const SEED_PRODUCTS = [
  p('paracetamol', 'Paracetamol 500 mg', 'Obat Bebas', 8000, 60, true, 'Tablet pereda nyeri dan penurun demam.'),
  p('vitamin-c', 'Vitamin C 500 mg', 'Vitamin', 45000, 35, true, 'Tablet vitamin C, isi 30.'),
  p('tensimeter', 'Tensimeter Digital', 'Alat Kesehatan', 325000, 8, true, 'Pengukur tekanan darah lengan atas dengan layar digital.'),
  p('obat-batuk', 'Sirup Obat Batuk 100 ml', 'Obat Bebas', 24000, 25, true, 'Sirup untuk membantu meredakan batuk.'),
  p('omega-3', 'Omega-3 Minyak Ikan', 'Suplemen', 119000, 18, true, 'Softgel minyak ikan, isi 60.'),
  p('termometer', 'Termometer Digital', 'Alat Kesehatan', 48000, 22, true, 'Termometer dengan pembacaan angka yang jelas.'),
  p('multivitamin', 'Multivitamin Harian', 'Vitamin', 68000, 30, true, 'Kapsul multivitamin, isi 30.'),
  p('masker', 'Masker Medis 3 Lapis', 'Produk Medis', 35000, 50, true, 'Masker sekali pakai, isi 50 lembar.'),
  p('antasida', 'Antasida Suspensi 60 ml', 'Obat Bebas', 12000, 28, false, 'Suspensi untuk keluhan asam lambung.'),
  p('oralit', 'Oralit (3 sachet)', 'Obat Bebas', 5000, 80, false, 'Garam rehidrasi oral untuk mengganti cairan tubuh.'),
  p('vitamin-d3', 'Vitamin D3 1000 IU', 'Vitamin', 79000, 20, false, 'Kapsul vitamin D3, isi 60.'),
  p('probiotik', 'Probiotik Kapsul', 'Suplemen', 135000, 12, false, 'Suplemen probiotik, isi 30 kapsul.'),
  p('zinc', 'Zinc 10 mg', 'Suplemen', 32000, 25, false, 'Tablet zinc, isi 30.'),
  p('oximeter', 'Pulse Oximeter', 'Alat Kesehatan', 145000, 10, false, 'Pengukur saturasi oksigen dan denyut nadi di ujung jari.'),
  p('stetoskop', 'Stetoskop Klasik', 'Alat Kesehatan', 189000, 6, false, 'Stetoskop satu sisi untuk pemeriksaan dasar.'),
  p('lotion', 'Body Lotion Pelembap 250 ml', 'Perawatan Tubuh', 39000, 24, false, 'Pelembap untuk membantu menjaga kelembapan kulit.'),
  p('hand-sanitizer', 'Hand Sanitizer 250 ml', 'Perawatan Tubuh', 27000, 40, false, 'Pembersih tangan tanpa bilas.'),
  p('sunscreen', 'Sunscreen SPF 30 50 ml', 'Perawatan Tubuh', 56000, 16, false, 'Tabir surya untuk pemakaian harian.'),
  p('p3k', 'Kotak P3K', 'Produk Medis', 98000, 9, false, 'Kotak penyimpanan perlengkapan pertolongan pertama.'),
  p('kasa', 'Kasa Gulung 5 cm', 'Produk Medis', 9000, 45, false, 'Kasa gulung untuk membalut luka.'),
  p('amoxicillin', 'Amoxicillin 500 mg', 'Produk Medis', 15000, 40, false, 'Antibiotik. Informasi katalog saja; wajib resep dokter dan verifikasi apoteker.', { requiresPrescription: true }),
  p('amlodipine', 'Amlodipine 5 mg', 'Produk Medis', 14000, 30, false, 'Obat tekanan darah. Informasi katalog saja; wajib resep dokter dan verifikasi apoteker.', { requiresPrescription: true }),
].map((x, i) => ({ ...x, order: i }))
