<script setup>
import { Trash2, ShoppingCart } from '@lucide/vue'
import { useShop, useUi } from '../stores'
import { rupiah } from '../composables/format'
import PageHead from '../components/PageHead.vue'
import QtyStepper from '../components/QtyStepper.vue'

const shop = useShop()
const ui = useUi()
</script>

<template>
  <PageHead title="Keranjang" />
  <div class="container-x py-8">
    <div v-if="!shop.lines.length" class="py-16 text-center" data-test="empty">
      <ShoppingCart :size="48" class="mx-auto text-slate-300" />
      <p class="my-4">Keranjang Anda masih kosong.</p>
      <RouterLink to="/shop" class="btn-primary">Mulai belanja</RouterLink>
    </div>
    <div v-else class="grid items-start gap-6 lg:grid-cols-[1fr_22rem]">
      <ul class="grid gap-3">
        <li v-for="l in shop.lines" :key="l.id" class="card flex flex-wrap items-center gap-4 p-3" data-test="line">
          <img :src="l.product.image" :alt="l.product.name" class="stage size-24 rounded-2xl" />
          <div class="min-w-40 flex-1">
            <RouterLink :to="`/product/${l.id}`" class="font-extrabold hover:text-medical">{{ l.product.name }}</RouterLink>
            <p class="text-sm text-slate-500">{{ rupiah(l.product.price) }}</p>
            <p v-if="l.qty > l.product.stock" class="text-xs font-bold text-red-600">Stok tinggal {{ l.product.stock }}. Kurangi jumlah atau hapus.</p>
          </div>
          <QtyStepper :value="l.qty" :max="l.product.stock" @change="(v) => ui.run(() => shop.setQty(l.id, Math.min(v, l.product.stock)))" />
          <b class="w-28 text-right">{{ rupiah(l.qty * l.product.price) }}</b>
          <button class="grid size-11 place-items-center rounded-full text-red-600 hover:bg-red-50" data-test="remove" :aria-label="'Hapus ' + l.product.name" @click="ui.run(() => shop.remove(l.id), 'Produk dihapus')"><Trash2 :size="19" /></button>
        </li>
      </ul>
      <aside class="card grid gap-3 p-6 lg:sticky lg:top-24">
        <h2 class="text-lg font-extrabold">Ringkasan</h2>
        <p class="flex justify-between"><span>{{ shop.count }} barang</span><b data-test="total">{{ rupiah(shop.total) }}</b></p>
        <p class="text-xs text-slate-500">Ongkos kirim (bila diantar) dikonfirmasi oleh toko.</p>
        <RouterLink to="/checkout" class="btn-primary">Lanjut ke Checkout</RouterLink>
        <button class="btn-ghost" @click="ui.run(shop.clearCart, 'Keranjang dikosongkan')">Kosongkan keranjang</button>
      </aside>
    </div>
  </div>
</template>
