<script setup>
import { Plus } from '@lucide/vue'
import { STORE } from '../config'
defineProps({ light: Boolean })
</script>

<template>
  <RouterLink to="/" class="flex items-center gap-2.5 max-[359px]:gap-1.5" :aria-label="STORE.name + ' — beranda'">
    <span class="grid size-10 place-items-center rounded-2xl max-[359px]:size-8 bg-gradient-to-br from-medical to-mint text-white shadow-lg shadow-medical/25">
      <Plus :size="24" :stroke-width="3.5" />
    </span>
    <span class="text-xl font-extrabold max-[359px]:text-base" :class="light ? 'text-white' : 'text-navy'">{{ STORE.name }}</span>
  </RouterLink>
</template>
