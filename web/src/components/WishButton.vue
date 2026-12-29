<script setup>
import { Heart } from '@lucide/vue'
import { useShop, useUi } from '../stores'
const props = defineProps({ id: String })
const shop = useShop()
const ui = useUi()
const toggle = () => ui.run(() => shop.toggleWish(props.id), shop.wished(props.id) ? 'Dihapus dari wishlist' : 'Disimpan ke wishlist')
</script>

<template>
  <button class="grid size-11 place-items-center rounded-full bg-white/90 shadow-md transition hover:scale-110" data-test="wish" :aria-pressed="shop.wished(id)" aria-label="Wishlist" @click="toggle">
    <Heart :size="19" :class="shop.wished(id) ? 'fill-rose-500 text-rose-500' : 'text-slate-500'" />
  </button>
</template>
