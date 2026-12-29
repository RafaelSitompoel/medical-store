<script setup>
import { onMounted, reactive, ref } from 'vue'
import { useRoute } from 'vue-router'
import { useShop, useUi } from '../stores'
import { api } from '../services/api'
import { tanggal } from '../composables/format'
import PageHead from '../components/PageHead.vue'
import Field from '../components/Field.vue'

const shop = useShop()
const ui = useUi()
const produk = useRoute().query.produk
const form = reactive({ name: '', contact: '', message: produk ? `Saya ingin bertanya tentang ${produk}. Saya memiliki resep dokter.` : '' })
const errors = ref({})
const messages = ref([])
const load = async () => (messages.value = await api.get('/messages'))
onMounted(load)

async function submit() {
  errors.value = {}
  await ui.run(async () => {
    try { await api.post('/messages', form) } catch (e) { errors.value = e.fields ?? {}; throw e }
    Object.assign(form, { name: '', contact: '', message: '' })
    await load()
  }, 'Pesan tersimpan di perangkat ini')
}
const destroy = (id) => ui.run(async () => { await api.delete(`/messages/${id}`); await load() }, 'Pesan dihapus')
</script>

<template>
  <PageHead title="Contact" text="Tulis pertanyaan Anda untuk apoteker atau tim toko." />
  <div class="container-x grid items-start gap-6 py-8 lg:grid-cols-[1.5fr_1fr]">
    <form class="card grid gap-4 p-6" data-test="contact" novalidate @submit.prevent="submit">
      <p class="rounded-2xl bg-amber-50 p-4 text-sm text-amber-900">Website ini belum memiliki server, sehingga pesan <b>belum terkirim ke toko</b> dan hanya disimpan di browser Anda. Untuk hal mendesak, hubungi atau datangi toko langsung.</p>
      <Field v-model="form.name" name="name" label="Nama" autocomplete="name" :error="errors.name" />
      <Field v-model="form.contact" name="contact" label="Email atau nomor HP" :error="errors.contact" />
      <Field v-model="form.message" name="message" :rows="5" label="Pesan" :error="errors.message" />
      <button class="btn-primary justify-self-start">Simpan pesan</button>
    </form>
    <div class="grid gap-4">
      <div class="card p-6 text-sm break-words">
        <h2 class="mb-3 text-lg font-extrabold">Lokasi</h2>
        <p class="font-bold">{{ shop.settings.location }}</p>
        <p>Alamat: {{ shop.settings.address || 'belum diisi' }}</p>
        <p>Telepon: <a v-if="shop.settings.phone" :href="'tel:' + shop.settings.phone" class="font-bold text-medical">{{ shop.settings.phone }}</a><span v-else>belum diisi</span></p>
        <p>Email: {{ shop.settings.email || 'belum diisi' }}</p>
        <p>Jam: {{ shop.settings.hours || 'belum diisi' }}</p>
      </div>
      <div v-if="messages.length" class="card p-6">
        <h2 class="mb-3 font-extrabold">Pesan tersimpan</h2>
        <div v-for="m in messages" :key="m.id" class="border-t border-slate-100 py-3 text-sm" data-test="message">
          <p class="break-words">{{ m.message }}</p>
          <p class="mt-1 flex justify-between text-slate-500"><span>{{ tanggal(m.createdAt) }}</span><button class="font-bold text-red-600" @click="destroy(m.id)">Hapus</button></p>
        </div>
      </div>
    </div>
  </div>
</template>
