import { defineStore } from 'pinia'
import { ref, computed, reactive } from 'vue'
import { api } from '../services/api'
import { STORE } from '../config'

export const useUi = defineStore('ui', () => {
  const toasts = ref([])
  const quickViewId = ref(null)
  const searchOpen = ref(false)
  let n = 0
  function toast(message, type = 'success') {
    const id = ++n
    toasts.value.push({ id, message, type })
    setTimeout(() => (toasts.value = toasts.value.filter((t) => t.id !== id)), 3500)
  }
  /** Jalankan aksi; pesan sukses hanya tampil setelah data tersimpan. */
  async function run(action, success) {
    try {
      const result = await action()
      if (success) toast(success)
      return result ?? true
    } catch (e) {
      toast(e.message || 'Terjadi kesalahan.', 'error')
      return false
    }
  }
  return { toasts, quickViewId, searchOpen, toast, run }
})

export const useShop = defineStore('shop', () => {
  const products = ref([])
  const cart = ref([])
  const wishlist = ref([])
  const settings = reactive({ ...STORE })
  const ready = ref(false)
  const error = ref('')

  const byId = computed(() => Object.fromEntries(products.value.map((p) => [p.id, p])))
  const lines = computed(() => cart.value.filter((c) => byId.value[c.id]).map((c) => ({ ...c, product: byId.value[c.id] })))
  const count = computed(() => lines.value.reduce((n, l) => n + l.qty, 0))
  const total = computed(() => lines.value.reduce((n, l) => n + l.qty * l.product.price, 0))

  const loadProducts = async () => (products.value = await api.get('/products'))
  const loadCart = async () => (cart.value = await api.get('/cart'))
  const loadWishlist = async () => (wishlist.value = await api.get('/wishlist'))
  const loadSettings = async () => {
    const saved = await api.get('/settings')
    Object.assign(settings, STORE, saved, { name: STORE.name, location: STORE.location })
  }
  async function load() {
    try {
      await Promise.all([loadProducts(), loadCart(), loadWishlist(), loadSettings()])
      error.value = ''
      ready.value = true
    } catch (e) {
      error.value = 'Penyimpanan lokal tidak bisa dibuka: ' + e.message
    }
  }

  const add = async (productId, qty = 1) => { await api.post('/cart', { productId, qty }); await loadCart() }
  const setQty = async (id, qty) => { await api.put(`/cart/${id}`, { qty }); await loadCart() }
  const remove = async (id) => { await api.delete(`/cart/${id}`); await loadCart() }
  const clearCart = async () => { await api.delete('/cart'); await loadCart() }
  const wished = (id) => wishlist.value.some((w) => w.id === id)
  async function toggleWish(id) {
    if (wished(id)) await api.delete(`/wishlist/${id}`)
    else await api.post('/wishlist', { productId: id })
    await loadWishlist()
  }
  async function checkout(payload) {
    const order = await api.post('/orders', payload)
    await Promise.all([loadCart(), loadProducts()])
    return order
  }

  return { products, cart, wishlist, settings, ready, error, byId, lines, count, total,
    load, loadProducts, loadCart, loadSettings, add, setQty, remove, clearCart, wished, toggleWish, checkout }
})
