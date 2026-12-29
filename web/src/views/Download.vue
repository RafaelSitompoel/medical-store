<script setup>
const base = import.meta.env.BASE_URL
import { onMounted, ref } from 'vue'
import { RotateCcw } from '@lucide/vue'
import { PLATFORMS, MANIFEST_URL } from '../data/downloads'
import PageHead from '../components/PageHead.vue'
import DownloadItem from '../components/DownloadItem.vue'

const releases = ref(null)
const error = ref('')
async function load() {
  error.value = ''
  releases.value = null
  try {
    const res = await fetch(MANIFEST_URL, { cache: 'no-store' })
    if (!res.ok) throw new Error()
    releases.value = (await res.json()).releases
  } catch {
    error.value = 'Daftar rilis tidak bisa dimuat. Periksa koneksi Anda.'
  }
}
onMounted(load)
</script>

<template>
  <PageHead title="Download Medical Store Application" text="Install aplikasi Medical Store pada perangkat Windows, Linux, dan macOS untuk pengalaman penggunaan desktop yang lebih nyaman." />
  <div class="container-x py-10">
    <img :src="base + 'images/app-icon.svg'" alt="Ikon aplikasi Medical Store" class="mb-6 size-20" />
    <div v-if="error" role="alert" class="card p-6 text-center">
      <p class="mb-3 font-bold text-red-600">{{ error }}</p>
      <button class="btn-primary" @click="load"><RotateCcw :size="17" />Retry</button>
    </div>
    <p v-else-if="!releases" class="py-16 text-center text-slate-500">Memeriksa ketersediaan…</p>
    <template v-else>
      <p v-if="!Object.keys(releases).length" class="mb-8 rounded-2xl bg-cyan-soft p-4 text-sm" data-test="none">Website ini dibangun tanpa file installer. Gunakan hasil build "website" dari GitHub Actions.</p>
      <section v-for="p in PLATFORMS" :key="p.os" v-show="p.items.some((i) => releases[i.id])" class="mb-12">
        <h2 class="text-2xl font-extrabold">{{ p.os }}</h2>
        <p class="mt-1 mb-5 text-sm text-slate-600">{{ p.note }}</p>
        <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          <DownloadItem v-for="i in p.items.filter((i) => releases[i.id])" :key="i.id" :item="i" :release="releases[i.id]" />
        </div>
      </section>
    </template>
  </div>
</template>
