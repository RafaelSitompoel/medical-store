<script setup>
import { computed, ref } from 'vue'
import { POSTS } from '../data/blog'
import PageHead from '../components/PageHead.vue'

const topic = ref('Semua')
const topics = ['Semua', ...new Set(POSTS.map((p) => p.topic))]
const list = computed(() => POSTS.filter((p) => topic.value === 'Semua' || p.topic === topic.value))
</script>

<template>
  <PageHead title="Blog Kesehatan" text="Bacaan singkat seputar obat dan kebiasaan sehat. Bukan pengganti saran dokter." />
  <div class="container-x py-8">
    <div class="mb-7 flex flex-wrap gap-2" role="group" aria-label="Topik">
      <button v-for="t in topics" :key="t" :class="topic === t ? 'btn-primary' : 'btn-ghost'" :aria-pressed="topic === t" @click="topic = t">{{ t }}</button>
    </div>
    <div class="grid gap-5 sm:grid-cols-2 lg:grid-cols-4">
      <RouterLink v-for="p in list" :key="p.slug" :to="`/blog/${p.slug}`" class="card group overflow-hidden transition hover:-translate-y-1" data-test="post">
        <div class="stage m-2 rounded-2xl"><img :src="p.image" alt="" class="aspect-[4/3] w-full object-contain p-4 transition group-hover:scale-108" /></div>
        <div class="p-4"><p class="eyebrow">{{ p.topic }}</p><h2 class="mt-1 font-extrabold group-hover:text-medical">{{ p.title }}</h2><p class="mt-2 text-sm text-slate-600">{{ p.summary }}</p></div>
      </RouterLink>
    </div>
  </div>
</template>
