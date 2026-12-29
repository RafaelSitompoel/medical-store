<script setup>
import ProductCard from './ProductCard.vue'
defineProps({ products: Array })
</script>

<template>
  <div class="grid grid-cols-1 gap-5 min-[480px]:grid-cols-2 md:grid-cols-3 xl:grid-cols-4">
    <ProductCard v-for="p in products" :key="p.id" :product="p" />
  </div>
</template>
