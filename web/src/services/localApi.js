import { tx } from './db'
import { CATEGORIES } from '../config'

export class ApiError extends Error {
  constructor(message, status = 400, fields = null) {
    super(message); this.status = status; this.fields = fields
  }
}
const fail = (m, status, fields) => { throw new ApiError(m, status, fields) }
const uid = () => Date.now().toString(36) + Math.random().toString(36).slice(2, 8)
const now = () => new Date().toISOString()
const clean = (v, max = 500) => String(v ?? '').trim().slice(0, max)
const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/
const PHONE = /^(\+62|62|0)\d{8,13}$/
const newest = (a, b) => b.createdAt.localeCompare(a.createdAt)
const invalid = (e) => Object.keys(e).length && fail('Periksa kembali isian formulir.', 422, e)

function checkProduct(p) {
  const e = {}
  if (!clean(p.name)) e.name = 'Nama wajib diisi.'
  if (!CATEGORIES.includes(p.category)) e.category = 'Kategori tidak dikenal.'
  if (!Number.isInteger(p.price) || p.price <= 0) e.price = 'Harga tidak valid.'
  if (!Number.isInteger(p.stock) || p.stock < 0) e.stock = 'Stok tidak valid.'
  invalid(e)
  return p
}

async function sellable(s, productId, qty) {
  const p = await s('products').get(productId)
  if (!p) fail('Produk tidak ditemukan.', 404)
  if (p.requiresPrescription) fail('Produk resep memerlukan verifikasi apoteker.', 403)
  if (!Number.isInteger(qty) || qty < 1) fail('Jumlah minimal 1.', 422)
  if (qty > p.stock) fail(p.stock ? `Stok ${p.name} tersisa ${p.stock}.` : `${p.name} sedang habis.`, 409)
  return p
}

const handlers = {
  products: {
    GET: (id) => tx(['products'], 'readonly', async (s) => {
      if (id) return (await s('products').get(id)) ?? fail('Produk tidak ditemukan.', 404)
      return (await s('products').all()).sort((a, b) => a.order - b.order)
    }),
    POST: (_, body) => tx(['products'], 'readwrite', async (s) => {
      const p = checkProduct({ requiresPrescription: false, featured: false, order: Date.now(), ...body, id: uid() })
      await s('products').put(p); return p
    }),
    PUT: (id, body) => tx(['products'], 'readwrite', async (s) => {
      const old = (await s('products').get(id)) ?? fail('Produk tidak ditemukan.', 404)
      const p = checkProduct({ ...old, ...body, id })
      await s('products').put(p); return p
    }),
    DELETE: (id) => tx(['products', 'cart', 'wishlist'], 'readwrite', async (s) => {
      for (const n of ['products', 'cart', 'wishlist']) await s(n).del(id)
      return { id }
    }),
  },

  cart: {
    GET: () => tx(['cart'], 'readonly', (s) => s('cart').all()),
    POST: (_, { productId, qty = 1 }) => tx(['cart', 'products'], 'readwrite', async (s) => {
      const old = await s('cart').get(productId)
      const total = (old?.qty ?? 0) + qty
      await sellable(s, productId, total)
      const item = { id: productId, qty: total }
      await s('cart').put(item); return item
    }),
    PUT: (id, { qty }) => tx(['cart', 'products'], 'readwrite', async (s) => {
      if (!(await s('cart').get(id))) fail('Item tidak ada di keranjang.', 404)
      await sellable(s, id, qty)
      await s('cart').put({ id, qty }); return { id, qty }
    }),
    DELETE: (id) => tx(['cart'], 'readwrite', async (s) => {
      if (id) await s('cart').del(id); else await s('cart').clear()
      return { id }
    }),
  },

  wishlist: {
    GET: () => tx(['wishlist'], 'readonly', (s) => s('wishlist').all()),
    POST: (_, { productId }) => tx(['wishlist', 'products'], 'readwrite', async (s) => {
      if (!(await s('products').get(productId))) fail('Produk tidak ditemukan.', 404)
      const item = { id: productId, createdAt: now() }
      await s('wishlist').put(item); return item
    }),
    DELETE: (id) => tx(['wishlist'], 'readwrite', async (s) => { await s('wishlist').del(id); return { id } }),
  },

  orders: {
    GET: (id) => tx(['orders'], 'readonly', async (s) => {
      if (id) return (await s('orders').get(id)) ?? fail('Pesanan tidak ditemukan.', 404)
      return (await s('orders').all()).sort(newest)
    }),
    // Pesanan, pengurangan stok, dan pengosongan keranjang terjadi atomik.
    POST: (_, { customer = {}, delivery, note }) => tx(['orders', 'cart', 'products'], 'readwrite', async (s) => {
      const c = {
        name: clean(customer.name, 80), phone: clean(customer.phone, 20).replace(/[\s-]/g, ''),
        email: clean(customer.email, 120), address: clean(customer.address, 300),
      }
      const e = {}
      if (c.name.length < 3) e.name = 'Nama minimal 3 huruf.'
      if (!PHONE.test(c.phone)) e.phone = 'Nomor HP tidak valid (contoh format: 08xx…).'
      if (c.email && !EMAIL.test(c.email)) e.email = 'Format email tidak valid.'
      if (!['ambil', 'antar'].includes(delivery)) e.delivery = 'Pilih cara penerimaan.'
      if (delivery === 'antar' && c.address.length < 10) e.address = 'Tulis alamat lengkap (minimal 10 karakter).'
      invalid(e)

      const cart = await s('cart').all()
      if (!cart.length) fail('Keranjang kosong.', 409)
      const items = []
      for (const { id, qty } of cart) {
        const p = await sellable(s, id, qty)
        items.push({ productId: id, name: p.name, image: p.image, price: p.price, qty })
        await s('products').put({ ...p, stock: p.stock - qty })
      }
      const order = {
        id: 'ORD-' + uid().toUpperCase(), createdAt: now(), status: 'Menunggu konfirmasi',
        customer: c, delivery, note: clean(note), items,
        total: items.reduce((n, i) => n + i.price * i.qty, 0),
      }
      await s('orders').put(order)
      await s('cart').clear()
      return order
    }),
    PUT: (id, { status }) => tx(['orders', 'products'], 'readwrite', async (s) => {
      const o = (await s('orders').get(id)) ?? fail('Pesanan tidak ditemukan.', 404)
      if (status !== 'Dibatalkan') fail('Perubahan status tidak diizinkan.', 403)
      if (o.status === 'Dibatalkan') fail('Pesanan sudah dibatalkan.', 409)
      for (const i of o.items) {
        const p = await s('products').get(i.productId)
        if (p) await s('products').put({ ...p, stock: p.stock + i.qty })
      }
      const next = { ...o, status }
      await s('orders').put(next); return next
    }),
    DELETE: (id) => tx(['orders'], 'readwrite', async (s) => {
      const o = await s('orders').get(id)
      if (o && o.status !== 'Dibatalkan') fail('Batalkan pesanan sebelum menghapusnya.', 409)
      await s('orders').del(id); return { id }
    }),
  },

  newsletter: {
    GET: () => tx(['newsletter'], 'readonly', async (s) => (await s('newsletter').all()).sort(newest)),
    POST: (_, body) => tx(['newsletter'], 'readwrite', async (s) => {
      const email = clean(body.email, 120).toLowerCase()
      if (!EMAIL.test(email)) fail('Format email tidak valid.', 422)
      if (await s('newsletter').get(email)) fail('Email ini sudah terdaftar.', 409)
      const item = { id: email, email, createdAt: now() }
      await s('newsletter').put(item); return item
    }),
    PUT: (id, body) => tx(['newsletter'], 'readwrite', async (s) => {
      const old = (await s('newsletter').get(id)) ?? fail('Email tidak ditemukan.', 404)
      const email = clean(body.email, 120).toLowerCase()
      if (!EMAIL.test(email)) fail('Format email tidak valid.', 422)
      await s('newsletter').del(id)
      const item = { ...old, id: email, email }
      await s('newsletter').put(item); return item
    }),
    DELETE: (id) => tx(['newsletter'], 'readwrite', async (s) => { await s('newsletter').del(id); return { id } }),
  },

  messages: {
    GET: () => tx(['messages'], 'readonly', async (s) => (await s('messages').all()).sort(newest)),
    POST: (_, b) => tx(['messages'], 'readwrite', async (s) => {
      const m = { id: uid(), createdAt: now(), name: clean(b.name, 80), contact: clean(b.contact, 120), message: clean(b.message, 1000) }
      const e = {}
      if (m.name.length < 3) e.name = 'Nama minimal 3 huruf.'
      if (!EMAIL.test(m.contact) && !PHONE.test(m.contact.replace(/[\s-]/g, ''))) e.contact = 'Isi email atau nomor HP yang valid.'
      if (m.message.length < 10) e.message = 'Pesan minimal 10 karakter.'
      invalid(e)
      await s('messages').put(m); return m
    }),
    DELETE: (id) => tx(['messages'], 'readwrite', async (s) => { await s('messages').del(id); return { id } }),
  },
}

// Dokumen tunggal: profil pelanggan & info toko
for (const key of ['profile', 'settings']) {
  handlers[key] = {
    GET: () => tx(['kv'], 'readonly', async (s) => (await s('kv').get(key))?.value ?? null),
    PUT: (_, body) => tx(['kv'], 'readwrite', async (s) => {
      const value = Object.fromEntries(Object.entries(body).map(([k, v]) => [k, clean(v, 300)]))
      if (value.email && !EMAIL.test(value.email)) fail('Format email tidak valid.', 422, { email: 'Format email tidak valid.' })
      for (const k of ['instagram', 'facebook', 'tiktok'])
        if (value[k] && !/^https:\/\/\S+$/.test(value[k])) fail('Tautan media sosial harus diawali https://', 422, { [k]: 'Harus diawali https://' })
      await s('kv').put({ id: key, value }); return value
    }),
    DELETE: () => tx(['kv'], 'readwrite', async (s) => { await s('kv').del(key); return null }),
  }
}

export async function localRequest(method, path, body = {}) {
  const [resource, id] = path.split('/').filter(Boolean)
  const handler = handlers[resource]?.[method]
  if (!handler) fail(`Operasi ${method} ${path} tidak tersedia.`, 404)
  // salinan polos agar objek reaktif Vue bisa disimpan
  return handler(id && decodeURIComponent(id), JSON.parse(JSON.stringify(body)))
}
