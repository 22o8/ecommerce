<template>
  <div class="card-soft p-6 md:p-10">
    <h1 class="text-2xl md:text-3xl font-black rtl-text">{{ title }}</h1>
    <p class="mt-1 text-xs text-muted rtl-text">{{ content.updated }}</p>
    <p class="mt-4 text-muted rtl-text leading-8">{{ content.intro }}</p>
    <section v-for="s in content.sections" :key="s.title" class="mt-6">
      <h2 class="text-lg font-extrabold rtl-text">{{ s.title }}</h2>
      <p v-for="line in s.body" :key="line" class="mt-2 text-muted rtl-text leading-8">{{ line }}</p>
    </section>
    <div class="mt-8">
      <NuxtLink to="/">
        <UiButton variant="secondary">
          <Icon name="mdi:home-outline" class="text-lg" />
          <span class="rtl-text">{{ t('nav.home') }}</span>
        </UiButton>
      </NuxtLink>
    </div>
  </div>
</template>

<script setup lang="ts">
import UiButton from '~/components/ui/UiButton.vue'
import type { LegalDoc } from '~/data/legal'
const props = defineProps<{ title: string; doc: Record<'ar' | 'en', LegalDoc> }>()
const { t, locale } = useI18n()
const content = computed(() => props.doc[locale.value])
</script>
