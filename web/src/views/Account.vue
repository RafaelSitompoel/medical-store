<script setup>
import { computed, onMounted, reactive, ref } from 'vue'
import { useShop, useUi } from '../stores'
import { api } from '../services/api'
import PageHead from '../components/PageHead.vue'
import Field from '../components/Field.vue'
import ProductGrid from '../components/ProductGrid.vue'

const shop = useShop()
const ui = useUi()
const empty = { name: '', phone: '', email: '', address: '' }
const form = reactive({ ...empty })
const errors = ref({})
const emails = ref([])
const wished = computed(() => shop.products.filter((p) => shop.wished(p.id)))
const loadEmails = async () => (emails.value = await api.get('/newsletter'))

onMounted(async () => { Object.assign(form, await api.get('/profile')); await loadEmails() })

async function save() {
  errors.value = {}
  await ui.run(async () => {
    try { await api.put('/profile', form) } catch (e) { errors.value = e.fields ?? {}; throw e }
  }, 'Profil disimpan')
}
const clear = () => ui.run(async () => { await api.delete('/profile'); Object.assign(form, empty) }, 'Profil dihapus')
const unsubscribe = (id) => ui.run(async () => { await api.delete(`/newsletter/${encodeURIComponent(id)}`); await loadEmails() }, 'Email dihapus dari daftar')
</script>

<template>
  <PageHead title="Akun" text="Profil lokal tanpa kata sandi. Data hanya tersimpan di browser ini dan dipakai untuk mengisi checkout." />
  <div class="container-x py-8">
    <div class="grid items-start gap-6 lg:grid-cols-[2fr_1fr]">
      <form class="card grid gap-4 p-6 sm:grid-cols-2" data-test="profile" novalidate @submit.prevent="save">
        <Field v-model="form.name" name="name" label="Nama" autocomplete="name" />
        <Field v-model="form.phone" name="phone" type="tel" label="Nomor HP" autocomplete="tel" />
        <Field v-model="form.email" name="email" type="email" label="Email" class="sm:col-span-2" :error="errors.email" />
        <Field v-model="form.address" name="address" :rows="3" label="Alamat" class="sm:col-span-2" />
        <div class="flex flex-wrap gap-2 sm:col-span-2"><button class="btn-primary">Simpan profil</button><button type="button" class="btn-ghost" @click="clear">Hapus profil</button></div>
      </form>
      <div class="card grid gap-3 p-6">
        <RouterLink to="/orders" class="btn-primary">Riwayat Pesanan</RouterLink>
        <h2 class="mt-2 font-extrabold">Langganan newsletter</h2>
        <p v-if="!emails.length" class="text-sm text-slate-500">Belum ada email terdaftar.</p>
        <p v-for="e in emails" :key="e.id" class="flex items-center justify-between gap-2 text-sm"><span class="break-all">{{ e.email }}</span><button class="font-bold text-red-600" @click="unsubscribe(e.id)">Hapus</button></p>
      </div>
    </div>
    <h2 class="mt-14 mb-6 text-2xl font-extrabold">Wishlist ({{ wished.length }})</h2>
    <p v-if="!wished.length" class="text-slate-500">Tekan ikon hati pada produk untuk menyimpannya di sini.</p>
    <ProductGrid :products="wished" />
  </div>
</template>
