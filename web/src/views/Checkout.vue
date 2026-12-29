<script setup>
import { onMounted, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { useShop, useUi } from '../stores'
import { api } from '../services/api'
import { rupiah } from '../composables/format'
import PageHead from '../components/PageHead.vue'
import Field from '../components/Field.vue'

const shop = useShop()
const ui = useUi()
const router = useRouter()
const form = reactive({ name: '', phone: '', email: '', address: '' })
const delivery = ref('ambil')
const note = ref('')
const errors = ref({})
const busy = ref(false)

onMounted(async () => Object.assign(form, await api.get('/profile')))

async function submit() {
  if (busy.value) return
  busy.value = true
  errors.value = {}
  try {
    // selesai hanya setelah transaksi IndexedDB commit
    const order = await shop.checkout({ customer: form, delivery: delivery.value, note: note.value })
    ui.toast('Pesanan tersimpan')
    router.push({ path: '/orders', query: { new: order.id } })
  } catch (e) {
    errors.value = e.fields ?? {}
    ui.toast(e.message, 'error')
    busy.value = false
  }
}
</script>

<template>
  <PageHead title="Checkout" text="Pesanan dicatat di perangkat ini. Pembayaran dilakukan langsung saat barang diterima." />
  <div class="container-x py-8">
    <div v-if="!shop.lines.length" class="py-16 text-center">
      <p class="mb-4">Keranjang kosong, belum ada yang bisa di-checkout.</p>
      <RouterLink to="/shop" class="btn-primary">Ke Shop</RouterLink>
    </div>
    <form v-else class="grid items-start gap-6 lg:grid-cols-[1fr_22rem]" data-test="checkout" novalidate @submit.prevent="submit">
      <div class="card grid gap-4 p-6 sm:grid-cols-2">
        <Field v-model="form.name" name="name" label="Nama lengkap" autocomplete="name" :error="errors.name" />
        <Field v-model="form.phone" name="phone" type="tel" label="Nomor HP" autocomplete="tel" :error="errors.phone" />
        <Field v-model="form.email" name="email" type="email" label="Email (opsional)" autocomplete="email" class="sm:col-span-2" :error="errors.email" />
        <fieldset class="sm:col-span-2">
          <legend class="mb-2 text-sm font-bold">Cara penerimaan</legend>
          <div class="grid gap-2 sm:grid-cols-2">
            <label v-for="[v, t] in [['ambil', 'Ambil di toko — bayar di tempat'], ['antar', 'Diantar — bayar saat diterima (COD)']]" :key="v" class="flex cursor-pointer gap-3 rounded-2xl border p-4 text-sm" :class="delivery === v ? 'border-medical bg-cyan-soft' : 'border-slate-200'">
              <input v-model="delivery" type="radio" name="delivery" :value="v" />{{ t }}
            </label>
          </div>
        </fieldset>
        <Field v-if="delivery === 'antar'" v-model="form.address" name="address" :rows="3" label="Alamat pengantaran" autocomplete="street-address" class="sm:col-span-2" :error="errors.address" />
        <Field v-model="note" name="note" :rows="2" label="Catatan (opsional)" class="sm:col-span-2" />
      </div>
      <aside class="card grid gap-3 p-6 lg:sticky lg:top-24">
        <h2 class="text-lg font-extrabold">Pesanan</h2>
        <p v-for="l in shop.lines" :key="l.id" class="flex justify-between gap-3 text-sm"><span>{{ l.qty }} × {{ l.product.name }}</span><b>{{ rupiah(l.qty * l.product.price) }}</b></p>
        <p class="flex justify-between border-t border-slate-100 pt-3 text-lg font-extrabold"><span>Total</span><span>{{ rupiah(shop.total) }}</span></p>
        <p class="text-xs text-slate-500">Belum termasuk ongkos kirim.</p>
        <button class="btn-primary" :disabled="busy">{{ busy ? 'Menyimpan…' : 'Buat Pesanan' }}</button>
      </aside>
    </form>
  </div>
</template>
