<script setup>
import { CircleCheck, CircleAlert } from '@lucide/vue'
import { useUi } from '../stores'
const ui = useUi()
</script>

<template>
  <div class="pointer-events-none fixed inset-x-4 bottom-4 z-[60] flex flex-col items-center gap-2 sm:left-auto sm:items-end" aria-live="polite">
    <p v-for="t in ui.toasts" :key="t.id" data-test="toast" class="rise flex items-center gap-2 rounded-2xl px-4 py-3 text-sm font-bold text-white shadow-xl" :class="t.type === 'error' ? 'bg-red-600' : 'bg-navy'">
      <CircleAlert v-if="t.type === 'error'" :size="18" /><CircleCheck v-else :size="18" />{{ t.message }}
    </p>
  </div>
</template>
