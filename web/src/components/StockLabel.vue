<script setup>
defineProps({ product: Object })
</script>

<template>
  <p class="text-xs font-bold" data-test="stock" :class="product.requiresPrescription ? 'text-amber-700' : product.stock < 1 ? 'text-red-600' : product.stock <= 8 ? 'text-amber-700' : 'text-mint'">
    {{ product.requiresPrescription ? 'Wajib resep dokter' : product.stock < 1 ? 'Stok habis' : `Stok: ${product.stock}` }}
  </p>
</template>
