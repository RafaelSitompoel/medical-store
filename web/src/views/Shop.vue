<script setup>
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useShop } from '../stores'
import { CATEGORIES } from '../config'
import PageHead from '../components/PageHead.vue'
import ProductGrid from '../components/ProductGrid.vue'

const shop = useShop()
const route = useRoute()
const router = useRouter()
const PER_PAGE = 8
const shown = ref(PER_PAGE)

// Filter disimpan di URL agar bisa dibagikan dan tetap ada saat refresh
const param = (key) => computed({
  get: () => String(route.query[key] ?? ''),
  set: (v) => router.replace({ query: { ...route.query, [key]: v === '' ? undefined : v } }),
})
const q = param('q'), cat = param('cat'), min = param('min'), max = param('max'), sort = param('sort')

const results = computed(() => {
  const s = q.value.trim().toLowerCase()
  const lo = Number(min.value) || 0
  const hi = Number(max.value) || Infinity
  const list = shop.products.filter((p) =>
    (!s || `${p.name} ${p.category} ${p.description}`.toLowerCase().includes(s)) &&
    (!cat.value || p.category === cat.value) && p.price >= lo && p.price <= hi)
  if (sort.value === 'asc') list.sort((a, b) => a.price - b.price)
  if (sort.value === 'desc') list.sort((a, b) => b.price - a.price)
  return list
})
watch(() => route.query, () => (shown.value = PER_PAGE))
const reset = () => router.replace({ query: {} })
</script>

<template>
  <PageHead title="Shop" text="Semua produk. Cari, saring berdasarkan kategori dan harga, lalu urutkan." />
  <div class="container-x py-8">
    <form class="card grid gap-3 p-4 sm:grid-cols-2 lg:grid-cols-[2fr_1.2fr_1fr_1fr_1.2fr]" data-test="filters" @submit.prevent>
      <label class="text-xs font-bold">Cari produk<input v-model="q" type="search" name="q" class="input mt-1 font-normal" placeholder="Nama produk…" /></label>
      <label class="text-xs font-bold">Kategori
        <select v-model="cat" name="cat" class="input mt-1 font-normal"><option value="">Semua kategori</option><option v-for="c in CATEGORIES" :key="c">{{ c }}</option></select>
      </label>
      <label class="text-xs font-bold">Harga min (Rp)<input v-model="min" name="min" type="number" min="0" class="input mt-1 font-normal" /></label>
      <label class="text-xs font-bold">Harga maks (Rp)<input v-model="max" name="max" type="number" min="0" class="input mt-1 font-normal" /></label>
      <label class="text-xs font-bold">Urutkan
        <select v-model="sort" name="sort" class="input mt-1 font-normal"><option value="">Rekomendasi</option><option value="asc">Harga terendah</option><option value="desc">Harga tertinggi</option></select>
      </label>
    </form>
    <div class="my-5 flex flex-wrap items-center justify-between gap-2">
      <p class="text-sm text-slate-600" data-test="count">{{ results.length }} produk ditemukan</p>
      <button v-if="Object.keys(route.query).length" class="btn-ghost" @click="reset">Hapus filter</button>
    </div>
    <ProductGrid :products="results.slice(0, shown)" />
    <p v-if="!results.length" class="py-16 text-center text-slate-500">Tidak ada produk yang cocok dengan filter ini.</p>
    <div v-if="results.length > shown" class="mt-10 text-center">
      <button class="btn-primary" data-test="more" @click="shown += PER_PAGE">Load More ({{ results.length - shown }} lagi)</button>
    </div>
  </div>
</template>
