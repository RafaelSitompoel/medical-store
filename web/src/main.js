import { createApp } from 'vue'
import { createPinia } from 'pinia'
import '@fontsource-variable/manrope'
import './style.css'
import App from './App.vue'
import router from './router'

// Muncul halus saat elemen masuk layar
const reveal = {
  mounted(el) {
    el.classList.add('reveal')
    el._io = new IntersectionObserver(([e]) => {
      if (e.isIntersecting) { el.classList.add('in'); el._io.disconnect() }
    }, { threshold: 0.08 })
    el._io.observe(el)
  },
  unmounted: (el) => el._io?.disconnect(),
}

createApp(App).use(createPinia()).use(router).directive('reveal', reveal).mount('#app')
