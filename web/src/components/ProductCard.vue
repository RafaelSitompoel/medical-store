<script setup>
import { Eye } from '@lucide/vue'
import { useUi } from '../stores'
import { rupiah } from '../composables/format'
import ProductActions from './ProductActions.vue'
import WishButton from './WishButton.vue'
import StockLabel from './StockLabel.vue'

defineProps({ product: Object })
const ui = useUi()
</script>

<template>
  <article class="card group flex min-w-0 flex-col overflow-hidden transition duration-300 hover:-translate-y-1.5 hover:shadow-2xl hover:shadow-medical/15" data-test="product">
    <div class="stage relative m-2 rounded-2xl">
      <RouterLink :to="`/product/${product.id}`" :aria-label="'Detail ' + product.name">
        <img :src="product.image" :alt="product.name" width="720" height="720" loading="lazy" class="aspect-square w-full object-contain p-3 transition duration-500 group-hover:scale-108" />
      </RouterLink>
      <WishButton :id="product.id" class="absolute top-2 right-2" />
    </div>
    <div class="flex flex-1 flex-col gap-1.5 p-4 pt-2">
      <p class="text-xs font-semibold text-slate-500">{{ product.category }}</p>
      <h3 class="leading-snug font-extrabold"><RouterLink :to="`/product/${product.id}`" class="hover:text-medical">{{ product.name }}</RouterLink></h3>
      <p class="text-lg font-extrabold text-medical">{{ rupiah(product.price) }}</p>
      <StockLabel :product="product" />
      <div class="mt-auto grid gap-2 pt-3">
        <ProductActions :product="product" />
        <button class="btn-ghost" data-test="quick" @click="ui.quickViewId = product.id"><Eye :size="17" />Quick View</button>
      </div>
    </div>
  </article>
</template>
