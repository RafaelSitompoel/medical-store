<script setup>
defineProps({ label: String, error: String, type: { type: String, default: 'text' }, rows: Number })
const model = defineModel({ type: String })
</script>

<template>
  <label class="block text-sm font-bold">{{ label }}
    <textarea v-if="rows" v-model="model" v-bind="$attrs" :rows="rows" class="input mt-1.5 font-normal" :aria-invalid="!!error" />
    <input v-else v-model="model" v-bind="$attrs" :type="type" class="input mt-1.5 font-normal" :aria-invalid="!!error" />
    <span v-if="error" class="mt-1 block text-xs text-red-600" data-test="error">{{ error }}</span>
  </label>
</template>
<script>
export default { inheritAttrs: false }
</script>
