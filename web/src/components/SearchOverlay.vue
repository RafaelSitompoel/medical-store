<script setup>
import { ref, computed, watch, nextTick } from 'vue'
import { useRouter, useRoute } from 'vue-router'
import { Search, X } from '@lucide/vue'
import { useShop, useUi } from '../stores'
import { rupiah } from '../composables/format'

const shop = useShop()
const ui = useUi()
const router = useRouter()
const route = useRoute()
const q = ref('')
const input = ref()
const results = computed(() => {
  const s = q.value.trim().toLowerCase()
  return s ? shop.products.filter((p) => `${p.name} ${p.category}`.toLowerCase().includes(s)).slice(0, 5) : []
})
watch(() => ui.searchOpen, async (v) => { if (v) { q.value = ''; await nextTick(); input.value?.focus() } })
watch(() => route.fullPath, () => (ui.searchOpen = false))
function submit() {
  ui.searchOpen = false
  router.push({ path: '/shop', query: q.value.trim() ? { q: q.value.trim() } : {} })
}
</script>

<template>
  <div v-if="ui.searchOpen" class="fixed inset-0 z-50 bg-navy/40 p-4 pt-20 backdrop-blur-sm" role="dialog" aria-modal="true" aria-label="Pencarian" @click.self="ui.searchOpen = false" @keydown.esc="ui.searchOpen = false">
    <div class="card mx-auto max-w-xl p-4">
      <form class="flex items-center gap-2" role="search" @submit.prevent="submit">
        <input ref="input" v-model="q" class="input" type="search" placeholder="Cari obat atau alat kesehatan…" aria-label="Kata kunci" />
        <button class="btn-primary !px-4" aria-label="Cari"><Search :size="18" /></button>
        <button type="button" class="btn-ghost !px-3" aria-label="Tutup" @click="ui.searchOpen = false"><X :size="18" /></button>
      </form>
      <ul v-if="results.length" class="mt-3">
        <li v-for="p in results" :key="p.id">
          <RouterLink :to="`/product/${p.id}`" class="flex items-center gap-3 rounded-2xl p-2 hover:bg-cyan-soft">
            <img :src="p.image" alt="" class="size-14" />
            <span class="min-w-0 flex-1"><b class="block truncate">{{ p.name }}</b><small class="text-slate-500">{{ p.category }}</small></span>
            <b class="text-medical">{{ rupiah(p.price) }}</b>
          </RouterLink>
        </li>
      </ul>
      <p v-else-if="q.trim()" class="p-4 text-center text-slate-500">Tidak ada produk yang cocok.</p>
    </div>
  </div>
</template>
