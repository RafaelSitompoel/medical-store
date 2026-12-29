<script setup>
const items = ['HEALTH IS YOUR PRIORITY', 'TRUSTED MEDICAL PRODUCTS', 'YOUR HEALTH MATTERS', 'QUALITY HEALTHCARE PRODUCTS']
</script>

<template>
  <div class="overflow-hidden bg-navy py-4 text-white" data-test="marquee">
    <p class="sr-only">{{ items.join(', ') }}</p>
    <!-- dua salinan identik; bergeser tepat 50% sehingga tidak ada lompatan -->
    <div class="marquee-track" aria-hidden="true">
      <div v-for="half in 2" :key="half" class="flex shrink-0">
        <template v-for="r in 2" :key="r">
          <span v-for="t in items" :key="t" class="text-sm font-extrabold tracking-[0.18em] whitespace-nowrap">{{ t }}<span class="mx-7 text-emerald-400">•</span></span>
        </template>
      </div>
    </div>
  </div>
</template>
