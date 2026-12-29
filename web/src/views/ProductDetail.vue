<script setup>
import { computed, ref } from 'vue'
import { useRoute } from 'vue-router'
import { ChevronLeft } from '@lucide/vue'
import { useShop } from '../stores'
import { rupiah } from '../composables/format'
import ProductActions from '../components/ProductActions.vue'
import ProductGrid from '../components/ProductGrid.vue'
import QtyStepper from '../components/QtyStepper.vue'
import StockLabel from '../components/StockLabel.vue'
import WishButton from '../components/WishButton.vue'

const shop = useShop()
const route = useRoute()
const id = route.params.id
const qty = ref(1)
const p = computed(() => shop.byId[id])
const related = computed(() => shop.products.filter((x) => x.category === p.value?.category && x.id !== id).slice(0, 4))
</script>

<template>
  <div class="container-x py-8">
    <RouterLink to="/shop" class="inline-flex items-center gap-1 text-sm font-bold text-medical"><ChevronLeft :size="17" />Kembali ke Shop</RouterLink>
    <p v-if="!p" class="py-24 text-center">Produk tidak ditemukan.</p>
    <template v-else>
      <div class="mt-5 grid gap-8 md:grid-cols-2">
        <div class="stage rise rounded-[2rem]"><img :src="p.image" :alt="p.name" class="float mx-auto aspect-square w-full max-w-lg object-contain p-8" /></div>
        <div class="rise flex flex-col justify-center gap-4">
          <p class="eyebrow">{{ p.category }}</p>
          <div class="flex items-start justify-between gap-3"><h1 class="text-3xl font-extrabold sm:text-4xl">{{ p.name }}</h1><WishButton :id="p.id" class="shrink-0" /></div>
          <p class="text-3xl font-extrabold text-medical">{{ rupiah(p.price) }}</p>
          <StockLabel :product="p" />
          <p class="leading-relaxed text-slate-600">{{ p.description }}</p>
          <p v-if="p.requiresPrescription" class="rounded-2xl bg-amber-50 p-4 text-sm text-amber-900">Informasi katalog saja. Pemesanan memerlukan resep dokter dan verifikasi apoteker di toko.</p>
          <p v-else class="rounded-2xl bg-cyan-soft p-4 text-sm">Baca aturan pakai dan peringatan pada kemasan. Tanyakan apoteker bila ragu.</p>
          <div class="flex flex-wrap gap-3">
            <QtyStepper v-if="!p.requiresPrescription && p.stock > 0" :value="qty" :max="p.stock" @change="qty = $event" />
            <ProductActions :product="p" :qty="qty" />
          </div>
        </div>
      </div>
      <section v-if="related.length" class="mt-20"><h2 class="mb-6 text-2xl font-extrabold">Produk terkait</h2><ProductGrid :products="related" /></section>
    </template>
  </div>
</template>
