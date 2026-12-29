<script setup>
const base = import.meta.env.BASE_URL
import { Search, ShoppingCart, ClipboardCheck, ShieldCheck } from '@lucide/vue'
import PageHead from '../components/PageHead.vue'
const steps = [
  [Search, 'Cari produk', 'Gunakan pencarian, kategori, dan filter harga di halaman Shop.'],
  [ShoppingCart, 'Masukkan keranjang', 'Jumlah dibatasi sesuai stok yang tersimpan.'],
  [ClipboardCheck, 'Buat pesanan', 'Isi data, pilih ambil di toko atau diantar, lalu sampaikan nomor pesanan ke toko.'],
]
</script>

<template>
  <PageHead title="Tentang SehatKita" text="Toko obat dan alat kesehatan di Siantar, Sumatera Utara." />
  <div class="container-x py-12">
    <div class="grid items-center gap-10 md:grid-cols-2">
      <div v-reveal class="grid gap-4 leading-relaxed text-slate-600">
        <h2 class="h2 text-navy">Kebutuhan kesehatan yang mudah ditemukan</h2>
        <p>Kami menyediakan obat bebas, vitamin, suplemen, alat kesehatan, perawatan tubuh, dan perlengkapan medis dalam satu katalog yang rapi.</p>
        <p>Setiap produk menampilkan harga dan stok yang jelas, sehingga Anda tahu apa yang tersedia sebelum memesan.</p>
      </div>
      <div v-reveal class="stage rounded-[2rem] p-6"><img :src="base + 'images/stetoskop.webp'" alt="Stetoskop" class="float mx-auto w-full max-w-sm" /></div>
    </div>
    <h2 class="h2 mt-20 mb-8">Cara memesan</h2>
    <ol class="grid gap-4 md:grid-cols-3">
      <li v-for="([icon, title, text], i) in steps" :key="title" v-reveal class="card p-6">
        <component :is="icon" :size="30" class="text-medical" />
        <h3 class="mt-4 text-lg font-extrabold">{{ i + 1 }}. {{ title }}</h3><p class="mt-2 text-sm text-slate-600">{{ text }}</p>
      </li>
    </ol>
    <div v-reveal class="mt-12 flex flex-col gap-4 rounded-3xl bg-cyan-soft p-7 sm:flex-row">
      <ShieldCheck :size="36" class="shrink-0 text-mint" />
      <p><b>Komitmen keamanan.</b> Obat resep tidak dapat dipesan lewat keranjang. Untuk keluhan yang berat atau tidak membaik, periksakan diri ke dokter.</p>
    </div>
  </div>
</template>
