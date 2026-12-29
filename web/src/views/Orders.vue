<script setup>
import { onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import { useShop, useUi } from '../stores'
import { api } from '../services/api'
import { rupiah, tanggal } from '../composables/format'
import PageHead from '../components/PageHead.vue'

const shop = useShop()
const ui = useUi()
const route = useRoute()
const orders = ref(null)
const load = async () => (orders.value = await api.get('/orders'))
onMounted(() => ui.run(load))

async function cancel(o) {
  if (!confirm(`Batalkan pesanan ${o.id}?`)) return
  await ui.run(async () => { await api.put(`/orders/${o.id}`, { status: 'Dibatalkan' }); await Promise.all([load(), shop.loadProducts()]) }, 'Pesanan dibatalkan, stok dikembalikan')
}
async function destroy(o) {
  if (!confirm(`Hapus ${o.id} dari riwayat?`)) return
  await ui.run(async () => { await api.delete(`/orders/${o.id}`); await load() }, 'Riwayat dihapus')
}
</script>

<template>
  <PageHead title="Riwayat Pesanan" text="Pesanan yang tersimpan di browser ini. Pesanan belum otomatis terkirim ke toko, jadi tunjukkan atau sampaikan nomor pesanan kepada toko." />
  <div class="container-x grid gap-4 py-8">
    <p v-if="orders && !orders.length" class="py-16 text-center">Belum ada pesanan. <RouterLink to="/shop" class="font-bold text-medical">Mulai belanja</RouterLink></p>
    <article v-for="o in orders" :key="o.id" class="card p-5" :class="route.query.new === o.id && 'ring-4 ring-mint/40'" data-test="order">
      <header class="flex flex-wrap justify-between gap-2">
        <div><h2 class="font-extrabold break-all">{{ o.id }}</h2><p class="text-sm text-slate-500">{{ tanggal(o.createdAt) }}</p></div>
        <span class="h-fit rounded-full px-3 py-1 text-xs font-extrabold" :class="o.status === 'Dibatalkan' ? 'bg-red-50 text-red-700' : 'bg-amber-50 text-amber-800'" data-test="status">{{ o.status }}</span>
      </header>
      <ul class="my-4 grid gap-2">
        <li v-for="i in o.items" :key="i.productId" class="flex items-center gap-3 text-sm"><img :src="i.image" alt="" class="stage size-12 rounded-xl" /><span class="flex-1">{{ i.qty }} × {{ i.name }}</span><b>{{ rupiah(i.price * i.qty) }}</b></li>
      </ul>
      <p class="text-sm text-slate-600">{{ o.customer.name }} · {{ o.customer.phone }} · {{ o.delivery === 'antar' ? 'Diantar ke ' + o.customer.address : 'Ambil di toko' }}</p>
      <p v-if="o.note" class="text-sm text-slate-600">Catatan: {{ o.note }}</p>
      <footer class="mt-4 flex flex-wrap items-center justify-between gap-3 border-t border-slate-100 pt-4">
        <b class="text-lg">Total {{ rupiah(o.total) }}</b>
        <button v-if="o.status !== 'Dibatalkan'" class="btn-ghost" data-test="cancel" @click="cancel(o)">Batalkan pesanan</button>
        <button v-else class="btn-ghost" data-test="delete" @click="destroy(o)">Hapus dari riwayat</button>
      </footer>
    </article>
  </div>
</template>
