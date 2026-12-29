<script setup>
import { onMounted } from 'vue'
import { useShop } from './stores'
import NavBar from './components/NavBar.vue'
import FooterBar from './components/FooterBar.vue'
import QuickView from './components/QuickView.vue'
import SearchOverlay from './components/SearchOverlay.vue'
import Toasts from './components/Toasts.vue'

const shop = useShop()
onMounted(shop.load)
</script>

<template>
  <NavBar />
  <main class="min-h-[70vh]">
    <div v-if="shop.error" class="container-x py-24 text-center" role="alert">
      <p class="font-bold">{{ shop.error }}</p>
      <button class="btn-primary mt-5" @click="shop.load">Coba lagi</button>
    </div>
    <p v-else-if="!shop.ready" class="py-32 text-center text-slate-500">Memuat data toko…</p>
    <RouterView v-else v-slot="{ Component, route }">
      <Transition name="page" mode="out-in">
        <component :is="Component" :key="route.path" />
      </Transition>
    </RouterView>
  </main>
  <FooterBar />
  <QuickView />
  <SearchOverlay />
  <Toasts />
</template>
