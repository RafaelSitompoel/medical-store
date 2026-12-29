<script setup>
import { computed } from 'vue'
import { ArrowRight, Pill, Citrus, Leaf, HeartPulse, Sparkles, BriefcaseMedical, ShieldCheck } from '@lucide/vue'
import { useShop } from '../stores'
import { CATEGORIES } from '../config'
import HeroSection from '../components/HeroSection.vue'
import Marquee from '../components/Marquee.vue'
import ProductGrid from '../components/ProductGrid.vue'

const shop = useShop()
const featured = computed(() => shop.products.filter((p) => p.featured).slice(0, 8))
const others = computed(() => shop.products.filter((p) => !p.featured && !p.requiresPrescription).slice(-8))
const icons = [Pill, Citrus, Leaf, HeartPulse, Sparkles, BriefcaseMedical]
</script>

<template>
  <HeroSection />
  <Marquee />

  <section class="container-x pt-20" data-test="featured">
    <div v-reveal class="mb-10 flex flex-wrap items-end justify-between gap-4">
      <div>
        <h2 class="h2">Featured Products</h2>
        <p class="mt-2 max-w-lg text-slate-600">Pilihan kebutuhan kesehatan harian. Stok yang tampil dibaca langsung dari penyimpanan.</p>
      </div>
      <RouterLink to="/shop" class="btn-ghost">View All Products <ArrowRight :size="17" /></RouterLink>
    </div>
    <ProductGrid :products="featured" />
    <div class="mt-10 text-center">
      <RouterLink to="/shop" class="btn-primary !px-9" data-test="view-all">View All Products <ArrowRight :size="18" /></RouterLink>
    </div>
  </section>

  <section v-reveal class="container-x pt-24">
    <h2 class="h2 mb-8">Belanja per kategori</h2>
    <div class="grid grid-cols-2 gap-3 md:grid-cols-3 lg:grid-cols-6">
      <RouterLink v-for="(c, i) in CATEGORIES" :key="c" :to="{ path: '/shop', query: { cat: c } }" class="card grid justify-items-center gap-3 p-5 text-center text-sm font-extrabold transition hover:-translate-y-1 hover:border-medical">
        <span class="grid size-14 place-items-center rounded-2xl bg-gradient-to-br from-cyan-soft to-blue-100 text-medical"><component :is="icons[i]" :size="26" /></span>{{ c }}
      </RouterLink>
    </div>
  </section>

  <section class="container-x pt-24">
    <div v-reveal class="mb-8">
      <h2 class="h2">Produk lainnya</h2>
      <p class="mt-2 text-slate-600">Lebih banyak pilihan untuk perawatan, alat ukur di rumah, dan perlengkapan medis.</p>
    </div>
    <ProductGrid :products="others" />
  </section>

  <section v-reveal class="container-x pt-24">
    <div class="flex flex-col items-start gap-5 rounded-[2rem] bg-gradient-to-br from-navy to-medical p-8 text-white md:flex-row md:items-center md:p-12">
      <ShieldCheck :size="52" class="shrink-0 text-emerald-300" />
      <div class="flex-1">
        <h2 class="text-2xl font-extrabold">Obat resep perlu verifikasi apoteker</h2>
        <p class="mt-2 text-blue-100">Produk resep hanya kami tampilkan sebagai informasi katalog dan tidak bisa dimasukkan ke keranjang.</p>
      </div>
      <RouterLink to="/contact" class="btn bg-white text-navy hover:-translate-y-0.5">Hubungi apoteker</RouterLink>
    </div>
  </section>
</template>
