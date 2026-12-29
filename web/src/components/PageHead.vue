<script setup>
defineProps({ title: String, text: String })
</script>

<template>
  <div class="hero-bg">
    <div class="container-x rise py-10 sm:py-14">
      <h1 class="text-3xl font-extrabold sm:text-5xl">{{ title }}</h1>
      <p v-if="text" class="mt-3 max-w-2xl text-slate-600">{{ text }}</p>
    </div>
  </div>
</template>
