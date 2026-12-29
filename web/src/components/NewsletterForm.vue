<script setup>
import { ref } from 'vue'
import { useUi } from '../stores'
import { api } from '../services/api'

const ui = useUi()
const email = ref('')
const busy = ref(false)
async function submit() {
  busy.value = true
  if (await ui.run(() => api.post('/newsletter', { email: email.value }), 'Email tersimpan di daftar newsletter')) email.value = ''
  busy.value = false
}
</script>

<template>
  <form class="flex flex-col gap-2 sm:flex-row" data-test="newsletter" novalidate @submit.prevent="submit">
    <input v-model="email" type="email" class="input !text-navy" placeholder="Alamat email Anda" aria-label="Email newsletter" autocomplete="email" />
    <button class="btn-primary shrink-0" :disabled="busy">Berlangganan</button>
  </form>
</template>
