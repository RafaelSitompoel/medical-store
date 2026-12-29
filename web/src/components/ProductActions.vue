<script setup>
import { ref } from 'vue'
import { ShoppingCart, ShieldCheck } from '@lucide/vue'
import { useShop, useUi } from '../stores'

const props = defineProps({ product: Object, qty: { type: Number, default: 1 } })
const shop = useShop()
const ui = useUi()
const busy = ref(false)
async function add() {
  busy.value = true
  await ui.run(() => shop.add(props.product.id, props.qty), `${props.product.name} masuk keranjang`)
  busy.value = false
}
</script>

<template>
  <RouterLink v-if="product.requiresPrescription" :to="{ path: '/contact', query: { produk: product.name } }" class="btn-ghost">
    <ShieldCheck :size="17" />Tanya apoteker
  </RouterLink>
  <button v-else class="btn-primary" data-test="add" :disabled="busy || product.stock < 1" @click="add">
    <ShoppingCart :size="17" />{{ product.stock < 1 ? 'Stok habis' : 'Add to Cart' }}
  </button>
</template>
