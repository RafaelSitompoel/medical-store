import { SEED_PRODUCTS } from '../data/seed'

const NAME = 'toko-obat'
const STORES = ['products', 'cart', 'orders', 'wishlist', 'newsletter', 'messages', 'kv']
let opening

export function openDb() {
  opening ??= new Promise((resolve, reject) => {
    const req = indexedDB.open(NAME, 2)
    req.onupgradeneeded = ({ oldVersion }) => {
      if (oldVersion === 1) {
        // versi 2: isi stok contoh Zinc pada browser yang sudah pernah membuka website
        const store = req.transaction.objectStore('products')
        store.get('zinc').onsuccess = ({ target }) => {
          if (target.result?.stock === 0) store.put({ ...target.result, stock: 25 })
        }
        return
      }
      for (const s of STORES) req.result.createObjectStore(s, { keyPath: 'id' })
      const products = req.transaction.objectStore('products')
      SEED_PRODUCTS.forEach((p) => products.put({ ...p, image: import.meta.env.BASE_URL + p.image.slice(1) }))
    }
    req.onsuccess = () => {
      req.result.onversionchange = () => { req.result.close(); opening = null }
      resolve(req.result)
    }
    req.onerror = () => { opening = null; reject(req.error) }
  })
  return opening
}

const wrap = (req) => new Promise((resolve, reject) => {
  req.onsuccess = () => resolve(req.result)
  req.onerror = () => reject(req.error)
})

/**
 * Jalankan fn di dalam SATU transaksi. Promise baru selesai setelah transaksi
 * benar-benar commit; jika fn melempar error, semua perubahan dibatalkan.
 */
export async function tx(names, mode, fn) {
  const db = await openDb()
  const t = db.transaction(names, mode)
  const done = new Promise((resolve, reject) => {
    t.oncomplete = resolve
    t.onabort = t.onerror = () => reject(t.error || new Error('Transaksi dibatalkan'))
  })
  done.catch(() => {})
  const s = (name) => {
    const o = t.objectStore(name)
    return {
      all: () => wrap(o.getAll()),
      get: (id) => wrap(o.get(id)),
      put: (v) => wrap(o.put(v)),
      del: (id) => wrap(o.delete(id)),
      clear: () => wrap(o.clear()),
    }
  }
  try {
    const result = await fn(s)
    await done
    return result
  } catch (e) {
    try { t.abort() } catch { /* sudah selesai */ }
    throw e
  }
}
