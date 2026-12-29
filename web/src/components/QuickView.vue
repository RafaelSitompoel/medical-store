<script setup>
import { computed, ref, watch, nextTick } from 'vue'
import { useRoute } from 'vue-router'
import { X } from '@lucide/vue'
import { useShop, useUi } from '../stores'
import { rupiah } from '../composables/format'
import ProductActions from './ProductActions.vue'
import StockLabel from './StockLabel.vue'

const shop = useShop()
const ui = useUi()
const route = useRoute()
const closeBtn = ref()
const p = computed(() => shop.byId[ui.quickViewId])
const close = () => (ui.quickViewId = null)
watch(() => ui.quickViewId, async (v) => {
  document.body.style.overflow = v ? 'hidden' : ''
  if (v) { await nextTick(); closeBtn.value?.focus() }
})
watch(() => route.fullPath, close)
</script>

<template>
  <div v-if="p" class="fixed inset-0 z-50 grid place-items-center overflow-y-auto bg-navy/50 p-4 backdrop-blur-sm" role="dialog" aria-modal="true" :aria-label="p.name" @click.self="close" @keydown.esc="close">
    <div class="card rise relative grid max-h-[90vh] w-full max-w-3xl gap-4 overflow-y-auto p-4 md:grid-cols-2" data-test="modal">
      <button ref="closeBtn" class="absolute top-3 right-3 z-10 grid size-10 place-items-center rounded-full bg-white shadow" aria-label="Tutup" @click="close"><X :size="20" /></button>
      <div class="stage rounded-2xl"><img :src="p.image" :alt="p.name" class="mx-auto aspect-square max-h-72 w-full object-contain p-4 md:max-h-none" /></div>
      <div class="flex flex-col justify-center gap-3 p-2">
        <p class="eyebrow">{{ p.category }}</p>
        <h2 class="text-2xl font-extrabold">{{ p.name }}</h2>
        <p class="text-2xl font-extrabold text-medical">{{ rupiah(p.price) }}</p>
        <StockLabel :product="p" />
        <p class="text-slate-600">{{ p.description }}</p>
        <ProductActions :product="p" />
        <RouterLink :to="`/product/${p.id}`" class="btn-ghost">Lihat detail lengkap</RouterLink>
      </div>
    </div>
  </div>
</template>
