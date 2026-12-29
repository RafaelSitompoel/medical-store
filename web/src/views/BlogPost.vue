<script setup>
import { useRoute } from 'vue-router'
import { ChevronLeft } from '@lucide/vue'
import { POSTS } from '../data/blog'
const post = POSTS.find((p) => p.slug === useRoute().params.slug)
</script>

<template>
  <article class="container-x !max-w-3xl py-10">
    <RouterLink to="/blog" class="inline-flex items-center gap-1 text-sm font-bold text-medical"><ChevronLeft :size="17" />Semua artikel</RouterLink>
    <p v-if="!post" class="py-20 text-center">Artikel tidak ditemukan.</p>
    <template v-else>
      <p class="eyebrow mt-6">{{ post.topic }}</p>
      <h1 class="mt-2 text-3xl font-extrabold sm:text-5xl">{{ post.title }}</h1>
      <p class="mt-4 text-lg text-slate-600">{{ post.summary }}</p>
      <div class="stage my-8 rounded-[2rem]"><img :src="post.image" alt="" class="mx-auto w-full max-w-xs p-4" /></div>
      <section v-for="[h, t] in post.body" :key="h" class="mb-6"><h2 class="text-xl font-extrabold">{{ h }}</h2><p class="mt-2 leading-relaxed text-slate-700">{{ t }}</p></section>
      <p class="rounded-2xl bg-cyan-soft p-4 text-sm">Informasi umum, bukan diagnosis. Konsultasikan kondisi Anda dengan dokter atau apoteker.</p>
    </template>
  </article>
</template>
