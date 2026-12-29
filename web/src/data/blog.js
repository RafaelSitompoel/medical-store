// Artikel edukasi umum. Minta apoteker toko meninjau sebelum dipublikasikan.
export const POSTS = [
  { slug: 'menyimpan-obat', title: 'Cara menyimpan obat di rumah', topic: 'Obat', image: import.meta.env.BASE_URL + 'images/p3k.webp',
    summary: 'Tempat yang salah bisa membuat obat lebih cepat rusak.',
    body: [
      ['Jauhkan dari panas dan lembap', 'Kamar mandi dan dekat kompor bukan tempat yang baik. Pilih lemari yang sejuk, kering, dan tidak terkena matahari langsung, kecuali kemasan memberi petunjuk lain.'],
      ['Simpan dalam kemasan asli', 'Kemasan asli memuat nama obat, aturan pakai, dan tanggal kedaluwarsa. Memindahkan obat ke wadah lain membuat informasi itu hilang.'],
      ['Aman dari anak', 'Letakkan di tempat tinggi atau terkunci. Jangan menyebut obat sebagai permen.'],
      ['Periksa berkala', 'Pisahkan obat kedaluwarsa atau yang berubah warna, bau, atau bentuk. Tanyakan apoteker cara membuangnya.'],
    ] },
  { slug: 'mengukur-tekanan-darah', title: 'Mengukur tekanan darah di rumah', topic: 'Alat Kesehatan', image: import.meta.env.BASE_URL + 'images/tensimeter.webp',
    summary: 'Posisi duduk dan waktu istirahat memengaruhi hasil.',
    body: [
      ['Istirahat dulu', 'Duduk tenang sekitar lima menit. Hindari kopi, rokok, dan olahraga sekitar 30 menit sebelumnya.'],
      ['Posisi yang benar', 'Punggung bersandar, kaki menapak lantai, lengan ditopang setinggi jantung, manset menempel langsung di kulit.'],
      ['Catat hasilnya', 'Ukur pada jam yang kurang lebih sama dan bawa catatannya saat kontrol. Jangan mengubah obat hanya berdasarkan hasil di rumah.'],
      ['Kapan harus segera ke dokter', 'Segera cari pertolongan bila ada nyeri dada, sesak, lemah pada satu sisi tubuh, atau bicara pelo, berapa pun angkanya.'],
    ] },
  { slug: 'membaca-label', title: 'Membaca label sebelum membeli', topic: 'Obat', image: import.meta.env.BASE_URL + 'images/paracetamol.webp',
    summary: 'Empat hal yang perlu dicek pada kemasan.',
    body: [
      ['Kandungan', 'Dua merek berbeda bisa berisi zat aktif yang sama. Meminumnya bersamaan dapat menyebabkan dosis berlebih.'],
      ['Aturan pakai', 'Ikuti takaran pada kemasan atau petunjuk dokter, jangan menambah sendiri.'],
      ['Peringatan', 'Ibu hamil, menyusui, anak, lansia, dan penderita penyakit tertentu sebaiknya bertanya dulu kepada apoteker.'],
      ['Tanggal kedaluwarsa dan izin edar', 'Pastikan kemasan utuh, belum kedaluwarsa, dan memiliki nomor izin edar BPOM.'],
    ] },
  { slug: 'kebiasaan-cuci-tangan', title: 'Kebiasaan sederhana: cuci tangan', topic: 'Gaya Hidup', image: import.meta.env.BASE_URL + 'images/hand-sanitizer.webp',
    summary: 'Langkah kecil yang membantu mencegah penularan penyakit.',
    body: [
      ['Kapan', 'Sebelum makan atau menyiapkan makanan, setelah dari toilet, setelah batuk atau bersin, dan setelah memegang sampah.'],
      ['Bagaimana', 'Gunakan sabun dan air mengalir sekitar 20 detik, termasuk sela jari dan bawah kuku.'],
      ['Hand sanitizer', 'Berguna bila tidak ada air, tetapi kurang efektif saat tangan terlihat kotor.'],
    ] },
]
