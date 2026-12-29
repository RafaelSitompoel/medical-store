<script setup>
import { reactive, ref } from 'vue'
import { MapPin, Phone, Mail, Clock, Pencil } from '@lucide/vue'
import { useShop, useUi } from '../stores'
import { api } from '../services/api'
import { CATEGORIES } from '../config'
import Logo from './Logo.vue'
import NewsletterForm from './NewsletterForm.vue'

const shop = useShop()
const ui = useUi()
const editing = ref(false)
const form = reactive({})
const fields = [
  ['address', 'Alamat toko'], ['phone', 'Nomor telepon'], ['email', 'Email'], ['hours', 'Jam operasional'],
  ['instagram', 'Tautan Instagram'], ['facebook', 'Tautan Facebook'], ['tiktok', 'Tautan TikTok'],
]
const social = [['instagram', 'Instagram'], ['facebook', 'Facebook'], ['tiktok', 'TikTok']]
function edit() {
  fields.forEach(([k]) => (form[k] = shop.settings[k]))
  editing.value = true
}
async function save() {
  if (await ui.run(async () => { await api.put('/settings', form); await shop.loadSettings() }, 'Info toko disimpan di perangkat ini')) editing.value = false
}
async function reset() {
  if (await ui.run(async () => { await api.delete('/settings'); await shop.loadSettings() }, 'Info toko dikembalikan ke bawaan')) editing.value = false
}
const links = [['/', 'Home'], ['/shop', 'Shop'], ['/about', 'About'], ['/blog', 'Blog'], ['/contact', 'Contact'], ['/orders', 'Riwayat Pesanan']]
</script>

<template>
  <footer class="mt-20 bg-navy text-slate-300" data-test="footer">
    <div class="container-x grid gap-10 py-14 sm:grid-cols-2 lg:grid-cols-[1.4fr_.8fr_.9fr_1.3fr]">
      <div>
        <Logo light />
        <p class="mt-4 text-sm leading-relaxed">Toko obat dan alat kesehatan untuk kebutuhan keluarga, berlokasi di {{ shop.settings.location }}.</p>
        <p class="mt-5 mb-2 text-sm font-bold text-white">Newsletter</p>
        <NewsletterForm class="!flex-col" />
      </div>
      <div>
        <h2 class="mb-4 font-extrabold text-white">Navigasi</h2>
        <ul class="grid gap-2.5 text-sm"><li v-for="[to, t] in links" :key="to"><RouterLink :to="to" class="hover:text-cyan-300">{{ t }}</RouterLink></li></ul>
      </div>
      <div>
        <h2 class="mb-4 font-extrabold text-white">Kategori</h2>
        <ul class="grid gap-2.5 text-sm"><li v-for="c in CATEGORIES" :key="c"><RouterLink :to="{ path: '/shop', query: { cat: c } }" class="hover:text-cyan-300">{{ c }}</RouterLink></li></ul>
      </div>
      <div class="min-w-0 text-sm break-words">
        <h2 class="mb-4 text-base font-extrabold text-white">Toko kami</h2>
        <ul class="grid gap-3">
          <li class="flex gap-3"><MapPin :size="18" class="shrink-0 text-cyan-300" /><span><b class="text-white uppercase">{{ shop.settings.location }}</b><br />{{ shop.settings.address || 'Alamat: belum diisi' }}</span></li>
          <li class="flex gap-3"><Phone :size="18" class="shrink-0 text-cyan-300" /><a v-if="shop.settings.phone" :href="'tel:' + shop.settings.phone">{{ shop.settings.phone }}</a><span v-else>Telepon: belum diisi</span></li>
          <li class="flex gap-3"><Mail :size="18" class="shrink-0 text-cyan-300" /><a v-if="shop.settings.email" :href="'mailto:' + shop.settings.email">{{ shop.settings.email }}</a><span v-else>Email: belum diisi</span></li>
          <li class="flex gap-3"><Clock :size="18" class="shrink-0 text-cyan-300" /><span>{{ shop.settings.hours || 'Jam operasional: belum diisi' }}</span></li>
        </ul>
        <h3 class="mt-5 mb-2 font-bold text-white">Media sosial</h3>
        <ul class="flex flex-wrap gap-x-4 gap-y-1">
          <li v-for="[k, t] in social" :key="k">
            <a v-if="shop.settings[k]" :href="shop.settings[k]" target="_blank" rel="noopener" class="font-bold text-cyan-300 hover:underline">{{ t }}</a>
            <span v-else class="text-slate-400">{{ t }}: belum diisi</span>
          </li>
        </ul>
        <button class="btn mt-5 border border-white/25 text-white hover:bg-white/10" data-test="edit-info" @click="edit"><Pencil :size="15" />Ubah info toko</button>
      </div>
    </div>
    <form v-if="editing" class="container-x pb-10" data-test="info-form" novalidate @submit.prevent="save">
      <div class="rounded-3xl bg-white p-5 text-navy">
        <p class="mb-4 text-sm text-slate-600">Perubahan hanya tersimpan di browser ini. Agar terlihat oleh semua pengunjung, isi file <code class="font-bold">src/config.js</code>.</p>
        <div class="grid gap-3 sm:grid-cols-2">
          <label v-for="[k, t] in fields" :key="k" class="text-sm font-bold">{{ t }}<input v-model="form[k]" :name="k" class="input mt-1 font-normal" /></label>
        </div>
        <div class="mt-4 flex flex-wrap gap-2">
          <button class="btn-primary">Simpan</button>
          <button type="button" class="btn-ghost" @click="editing = false">Batal</button>
          <button type="button" class="btn-ghost" @click="reset">Kembalikan bawaan</button>
        </div>
      </div>
    </form>
    <p class="border-t border-white/10 py-5 text-center text-xs">© {{ new Date().getFullYear() }} {{ shop.settings.name }} — {{ shop.settings.location }}</p>
  </footer>
</template>
