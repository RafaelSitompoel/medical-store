<script setup>
import { ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { Search, User, ShoppingCart, Menu, X, Download } from '@lucide/vue'
import { useShop, useUi } from '../stores'
import Logo from './Logo.vue'

const shop = useShop()
const ui = useUi()
const route = useRoute()
const open = ref(false)
watch(() => route.fullPath, () => (open.value = false))

const links = [['/', 'Home'], ['/shop', 'Shop'], ['/about', 'About'], ['/blog', 'Blog'], ['/contact', 'Contact']]
const active = (to) => (to === '/' ? route.path === '/' : route.path.startsWith(to) || (to === '/shop' && route.path.startsWith('/product/')))
const icon = 'relative grid size-10 place-items-center rounded-full transition hover:-translate-y-0.5 hover:bg-cyan-soft hover:text-medical max-[359px]:size-9 sm:size-11'
</script>

<template>
  <header class="sticky top-0 z-40 border-b border-slate-100 bg-white/85 backdrop-blur-xl">
    <nav class="container-x flex h-18 items-center justify-between gap-2" aria-label="Utama">
      <Logo />
      <ul class="hidden items-center gap-1 lg:flex">
        <li v-for="[to, text] in links" :key="to">
          <RouterLink
            :to="to" :aria-current="active(to) ? 'page' : undefined"
            class="relative block px-4 py-2 text-sm font-bold transition after:absolute after:inset-x-4 after:bottom-0 after:h-0.5 after:origin-left after:rounded after:bg-medical after:transition-transform hover:text-medical"
            :class="active(to) ? 'text-medical after:scale-x-100' : 'after:scale-x-0 hover:after:scale-x-100'"
          >{{ text }}</RouterLink>
        </li>
      </ul>
      <div class="flex items-center">
        <RouterLink to="/download" class="btn-primary mr-2 !hidden !px-4 text-xs whitespace-nowrap lg:!inline-flex" :aria-current="route.path === '/download' ? 'page' : undefined" data-test="nav-download">
          <Download :size="16" />DOWNLOAD APLIKASI
        </RouterLink>
        <button :class="icon" aria-label="Search" @click="ui.searchOpen = true"><Search :size="20" /></button>
        <RouterLink to="/account" :class="[icon, route.path === '/account' && 'bg-cyan-soft text-medical']" aria-label="Account"><User :size="20" /></RouterLink>
        <RouterLink to="/cart" :class="[icon, route.path === '/cart' && 'bg-cyan-soft text-medical']" :aria-label="`Shopping Cart, ${shop.count} barang`">
          <ShoppingCart :size="20" />
          <span v-if="shop.count" data-test="badge" class="absolute top-0 right-0 min-w-5 rounded-full bg-mint px-1 text-center text-[11px] leading-5 font-extrabold text-white">{{ shop.count }}</span>
        </RouterLink>
        <button :class="icon" class="lg:!hidden" :aria-expanded="open" aria-label="Menu" @click="open = !open">
          <X v-if="open" :size="22" /><Menu v-else :size="22" />
        </button>
      </div>
    </nav>
    <ul v-if="open" class="container-x grid gap-1 border-t border-slate-100 py-3 lg:hidden">
      <li v-for="[to, text] in links" :key="to">
        <RouterLink :to="to" class="block rounded-xl px-4 py-3 font-bold" :class="active(to) && 'bg-cyan-soft text-medical'">{{ text }}</RouterLink>
      </li>
      <li><RouterLink to="/download" class="btn-primary w-full" data-test="menu-download"><Download :size="17" />DOWNLOAD APLIKASI</RouterLink></li>
    </ul>
  </header>
</template>
