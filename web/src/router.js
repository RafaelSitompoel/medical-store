import { createRouter, createWebHistory } from 'vue-router'
import Home from './views/Home.vue'

const page = (path, name, title) => ({ path, name, meta: { title }, component: views[`./views/${name}.vue`] })
const views = import.meta.glob(['./views/*.vue', '!./views/Home.vue'])

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    { path: '/', name: 'Home', component: Home, meta: { title: 'Toko Obat & Alat Kesehatan' } },
    page('/shop', 'Shop', 'Shop'),
    page('/product/:id', 'ProductDetail', 'Detail Produk'),
    page('/about', 'About', 'About'),
    page('/blog', 'Blog', 'Blog'),
    page('/blog/:slug', 'BlogPost', 'Artikel'),
    page('/contact', 'Contact', 'Contact'),
    page('/cart', 'Cart', 'Keranjang'),
    page('/checkout', 'Checkout', 'Checkout'),
    page('/orders', 'Orders', 'Riwayat Pesanan'),
    page('/download', 'Download', 'Download Aplikasi'),
    page('/account', 'Account', 'Akun'),
    page('/:pathMatch(.*)*', 'NotFound', 'Tidak Ditemukan'),
  ],
  scrollBehavior(to, from, saved) {
    if (saved) return saved
    if (to.path !== from.path) return { top: 0 }
  },
})
router.afterEach((to) => (document.title = `${to.meta.title} — SehatKita`))
export default router
