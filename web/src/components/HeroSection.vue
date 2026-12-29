<script setup>
import { ref, onMounted, onUnmounted } from 'vue'
import { ArrowRight } from '@lucide/vue'

const base = import.meta.env.BASE_URL
const hero = ref()
let frame = 0, mx = 0, my = 0
const still = window.matchMedia('(prefers-reduced-motion: reduce)')

function paint() {
  frame = 0
  if (!hero.value || still.matches) return
  hero.value.style.setProperty('--mx', mx.toFixed(3))
  hero.value.style.setProperty('--my', my.toFixed(3))
  hero.value.style.setProperty('--sy', Math.min(window.scrollY, 900))
}
const queue = () => (frame ||= requestAnimationFrame(paint))
function move(e) {
  if (e.pointerType !== 'mouse') return
  const r = hero.value.getBoundingClientRect()
  mx = (e.clientX - r.left) / r.width - 0.5
  my = (e.clientY - r.top) / r.height - 0.5
  queue()
}
const leave = () => { mx = my = 0; queue() }
onMounted(() => window.addEventListener('scroll', queue, { passive: true }))
onUnmounted(() => { window.removeEventListener('scroll', queue); cancelAnimationFrame(frame) })

// [gambar, keterangan, posisi, kedalaman parallax, durasi float]
const objects = [
  ['cross', 'Simbol medis', 'left-[2%] top-[4%] w-[22%]', 40, 7],
  ['vitamin-c', 'Botol vitamin C', 'left-[20%] top-[6%] w-[62%] z-10', 14, 8],
  ['obat-batuk', 'Botol sirup', 'right-[-2%] top-[14%] w-[44%]', 26, 6.5],
  ['paracetamol', 'Strip tablet', 'left-[-3%] bottom-[5%] w-[46%] z-20', 34, 7.5],
  ['capsule', 'Kapsul', 'right-[6%] top-[0%] w-[24%] z-20', 60, 5.5],
  ['softgels', 'Kapsul lunak', 'right-[0%] bottom-[3%] w-[30%] z-20', 48, 6],
  ['tablets', 'Tablet', 'left-[43%] bottom-[-3%] w-[22%] z-30', 70, 5],
]
</script>

<template>
  <section ref="hero" class="hero-bg relative overflow-hidden" data-test="hero" @pointermove="move" @pointerleave="leave">
    <div class="container-x grid items-center gap-8 py-12 lg:min-h-[calc(100svh-9rem)] lg:grid-cols-2 lg:py-16">
      <div class="rise max-w-xl">
        <p class="eyebrow mb-4">Toko obat & alat kesehatan di Siantar</p>
        <h1 class="text-4xl leading-[1.05] font-extrabold sm:text-6xl">Sehat dimulai dari <span class="bg-gradient-to-r from-medical to-mint bg-clip-text text-transparent">pilihan yang tepat</span></h1>
        <p class="mt-5 text-lg leading-relaxed text-slate-600">Obat bebas, vitamin, suplemen, dan alat kesehatan untuk kebutuhan keluarga. Pilih produk, pesan, lalu toko mengonfirmasi pesanan Anda.</p>
        <div class="mt-8 flex flex-wrap gap-3">
          <RouterLink to="/shop" class="btn-primary !px-7">Shop Now <ArrowRight :size="18" /></RouterLink>
          <RouterLink to="/about" class="btn-ghost !px-7">Learn More</RouterLink>
        </div>
      </div>
      <div class="rise relative mx-auto aspect-square w-full max-w-[600px]" style="animation-delay: .15s">
        <div class="absolute inset-[9%] rounded-full border border-white/80 bg-white/45 shadow-2xl shadow-medical/10 backdrop-blur-md" />
        <div v-for="[img, alt, pos, depth, t] in objects" :key="img" class="layer absolute" :class="pos" :style="{ '--d': depth }">
          <img :src="`${base}images/${img}.webp`" :alt="alt" width="720" height="720" class="float w-full drop-shadow-2xl" :style="{ '--t': t + 's' }" />
        </div>
      </div>
    </div>
  </section>
</template>
