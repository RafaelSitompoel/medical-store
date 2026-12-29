<script setup>
import { Minus, Plus } from '@lucide/vue'
const props = defineProps({ value: Number, max: Number })
const emit = defineEmits(['change'])
const b = 'grid size-10 place-items-center rounded-full hover:bg-cyan-soft disabled:opacity-30'
</script>

<template>
  <div class="inline-flex items-center rounded-full border border-slate-200 bg-white p-0.5">
    <button type="button" :class="b" :disabled="value <= 1" aria-label="Kurangi jumlah" @click="emit('change', value - 1)"><Minus :size="16" /></button>
    <output class="w-9 text-center font-extrabold">{{ value }}</output>
    <button type="button" :class="b" :disabled="value >= props.max" aria-label="Tambah jumlah" @click="emit('change', value + 1)"><Plus :size="16" /></button>
  </div>
</template>
