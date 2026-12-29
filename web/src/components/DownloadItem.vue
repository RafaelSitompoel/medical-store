<script setup>
import { computed, onMounted, onUnmounted, ref } from 'vue'
import { Download, RotateCcw, X, CircleAlert, CircleCheck } from '@lucide/vue'

const props = defineProps({ item: Object, release: Object })
const state = ref('checking') // checking | ready | loading | done | error
const message = ref('')
const received = ref(0)
let controller
const fileUrl = () => import.meta.env.BASE_URL + props.release.url.replace(/^\//, '') + '?v=' + props.release.sha256.slice(0, 12)

const size = (n) => (n >= 1048576 ? (n / 1048576).toFixed(1) + ' MB' : (n / 1024).toFixed(1) + ' KB')
const percent = computed(() => Math.min(100, Math.floor((received.value / props.release.size) * 100)))
const date = computed(() => new Date(props.release.date + 'T00:00:00').toLocaleDateString('id-ID', { dateStyle: 'long' }))

function fail(text) { state.value = 'error'; message.value = text }

// Periksa bahwa URL benar-benar menyajikan file dengan ukuran yang tercatat
async function check() {
  const r = props.release
  if (!r) return
  state.value = 'checking'
  try {
    if (!r.url || !r.version || !r.size || !r.sha256) return fail('Data rilis tidak lengkap.')
    const res = await fetch(fileUrl(), { method: 'HEAD', cache: 'no-store' })
    const type = res.headers.get('content-type') || ''
    // Bila server mengompres kiriman, Content-Length bukan ukuran file asli.
    // Ukuran dan checksum tetap diperiksa setelah file selesai diunduh.
    const encoded = res.headers.get('content-encoding')
    const length = encoded && encoded !== 'identity' ? 0 : Number(res.headers.get('content-length'))
    if (!res.ok || type.includes('text/html')) return fail('File tidak ditemukan di server.')
    if (length && length !== r.size) return fail('Ukuran file di server tidak sesuai data rilis.')
    state.value = 'ready'
  } catch {
    fail('Tidak bisa menghubungi server. Periksa koneksi Anda.')
  }
}

async function download() {
  const r = props.release
  controller = new AbortController()
  state.value = 'loading'
  received.value = 0
  let stall
  const watch = () => { clearTimeout(stall); stall = setTimeout(() => controller.abort('stall'), 30000) }
  try {
    watch()
    const res = await fetch(fileUrl(), { signal: controller.signal, cache: 'no-store' })
    if (!res.ok || (res.headers.get('content-type') || '').includes('text/html')) return fail('File tidak ditemukan di server.')
    const reader = res.body.getReader()
    const chunks = []
    for (;;) {
      const { done, value } = await reader.read()
      if (done) break
      watch()
      chunks.push(value)
      received.value += value.length
    }
    if (received.value !== r.size) return fail('Unduhan tidak lengkap.')
    const blob = new Blob(chunks, { type: 'application/octet-stream' })
    if (crypto.subtle) {
      const digest = await crypto.subtle.digest('SHA-256', await blob.arrayBuffer())
      const hex = [...new Uint8Array(digest)].map((b) => b.toString(16).padStart(2, '0')).join('')
      if (hex !== r.sha256) return fail('File rusak (checksum tidak cocok).')
    }
    const a = document.createElement('a')
    a.href = URL.createObjectURL(blob)
    a.download = r.fileName
    a.click()
    setTimeout(() => URL.revokeObjectURL(a.href), 60000)
    state.value = 'done'
  } catch {
    if (controller.signal.aborted && controller.signal.reason === 'user') state.value = 'ready'
    else fail('Koneksi terputus saat mengunduh.')
  } finally {
    clearTimeout(stall)
  }
}
const cancel = () => controller?.abort('user')
onMounted(check)
onUnmounted(cancel)
</script>

<template>
  <article class="card flex min-w-0 flex-col gap-3 p-5" :data-test="'dl-' + item.id">
    <div>
      <h3 class="font-extrabold">{{ item.label }}</h3>
      <p class="text-sm text-slate-500">{{ item.format }} · {{ item.arch }}</p>
    </div>
    <dl v-if="release" class="grid grid-cols-[auto_1fr] gap-x-3 gap-y-1 text-sm">
      <dt class="text-slate-500">Versi</dt><dd class="font-bold">{{ release.version }}</dd>
      <dt class="text-slate-500">Ukuran</dt><dd class="font-bold">{{ size(release.size) }}</dd>
      <dt class="text-slate-500">Rilis</dt><dd class="font-bold">{{ date }}</dd>
      <dt class="text-slate-500">SHA-256</dt><dd class="font-mono text-xs break-all">{{ release.sha256 }}</dd>
    </dl>
    <div class="mt-auto grid gap-2" aria-live="polite">
      <p v-if="state === 'checking'" class="py-3 text-center text-sm text-slate-500">Memeriksa file…</p>
      <template v-else-if="state === 'loading'">
        <progress class="h-2 w-full accent-medical" :value="percent" max="100" />
        <p class="text-center text-sm">{{ percent }}% — {{ size(received) }} dari {{ size(release.size) }}</p>
        <button class="btn-ghost" @click="cancel"><X :size="16" />Batalkan</button>
      </template>
      <template v-else-if="state === 'error'">
        <p class="flex gap-2 text-sm font-bold text-red-600"><CircleAlert :size="18" class="shrink-0" />{{ message }}</p>
        <button class="btn-ghost" data-test="retry" @click="check"><RotateCcw :size="16" />Retry</button>
      </template>
      <template v-else>
        <p v-if="state === 'done'" class="flex items-center justify-center gap-2 text-sm font-bold text-mint"><CircleCheck :size="17" />File diterima, periksa folder unduhan.</p>
        <button class="btn-primary" data-test="download" @click="download"><Download :size="17" />Download</button>
      </template>
    </div>
  </article>
</template>
