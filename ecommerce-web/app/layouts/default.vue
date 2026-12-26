<template>
  <div class="min-h-screen bg-app relative overflow-x-clip">
    <GlobalEffects />
    <AppNavbar />
    <!-- قبل اختيار المتجر تظهر بطاقات المتاجر أولاً، وبعدها إعلانات المتجر المختار -->
    <div v-if="!choosing" class="global-ads-reserve global-ads-reserve--top">
      <GlobalAds zone="top" />
    </div>

    <main class="mx-auto max-w-7xl px-4 py-8">
      <slot />
    </main>


    <div v-if="!choosing" class="global-ads-reserve global-ads-reserve--bottom">
      <GlobalAds zone="bottom" />
    </div>
    <AppFooter />

    <PageNavigationControls />
    <NewUserWelcomeModal />

    <!-- Floating WhatsApp -->
    <a
      v-if="whats"
      class="wa-fab"
      :class="{ 'wa-fab--hint': showWaHint }"
      :href="waLink"
      target="_blank"
      rel="noreferrer"
      :title="t('whatsappOrder')"
      :aria-label="t('whatsappOrder')"
    >
      <span class="wa-fab__label rtl-text" :class="{ 'wa-fab__label--visible': showWaHint }">استشارة</span>
      <span class="wa-fab__icon-wrap" aria-hidden="true">
        <Icon name="mdi:whatsapp" class="wa-fab__icon" />
      </span>
    </a>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref } from 'vue'
import AppNavbar from '~/components/AppNavbar.vue'
import AppFooter from '~/components/AppFooter.vue'
import GlobalEffects from '~/components/appearance/GlobalEffects.vue'
import GlobalAds from '~/components/appearance/GlobalAds.vue'
import PageNavigationControls from '~/components/PageNavigationControls.vue'
import NewUserWelcomeModal from '~/components/NewUserWelcomeModal.vue'
const { t } = useI18n()
const route = useRoute()
const { code: marketCode, markets, load: loadMarkets } = useMarket()
await callOnce('markets', () => loadMarkets())
const choosing = computed(() => route.path === '/' && !marketCode.value && markets.value.length > 1)
const config = useRuntimeConfig()
const whats = String((config.public as any).whatsappNumber || '').trim()
const showWaHint = ref(false)
let waInterval: ReturnType<typeof setInterval> | null = null
let waHideTimeout: ReturnType<typeof setTimeout> | null = null

const waLink = computed(() => {
  const n = whats.replace(/[^0-9]/g, '')
  return n ? `https://wa.me/${n}` : '#'
})

function triggerWaHint() {
  showWaHint.value = true
  if (waHideTimeout) clearTimeout(waHideTimeout)
  waHideTimeout = setTimeout(() => {
    showWaHint.value = false
  }, 4200)
}

onMounted(() => {
  triggerWaHint()
  waInterval = setInterval(triggerWaHint, 30000)
})

onUnmounted(() => {
  if (waInterval) clearInterval(waInterval)
  if (waHideTimeout) clearTimeout(waHideTimeout)
})
</script>

<style scoped>

.global-ads-reserve--top{
  min-height: clamp(292px, 34vw, 540px);
}
.global-ads-reserve--bottom{
  min-height: 0;
}
@media(max-width:640px){
  .global-ads-reserve--top{ min-height: 304px; }
}
.wa-fab{
  position: fixed;
  inset-inline-end: 1.15rem;
  bottom: 1.15rem;
  z-index: 56;
  display: inline-flex;
  align-items: center;
  gap: .6rem;
  text-decoration: none;
  color: #fff;
}
.wa-fab__label{
  max-width: 0;
  opacity: 0;
  overflow: hidden;
  white-space: nowrap;
  padding: 0;
  border-radius: 999px;
  background: rgba(8,10,18,.92);
  color: #fff;
  border: 1px solid rgba(255,255,255,.12);
  box-shadow: 0 18px 36px rgba(0,0,0,.18);
  transition: max-width .35s ease, opacity .25s ease, padding .35s ease, transform .35s ease;
  transform: translateX(.35rem);
  font-weight: 900;
  font-size: .96rem;
}
.wa-fab__label--visible{
  max-width: 8rem;
  opacity: 1;
  padding: .78rem 1rem;
  transform: translateX(0);
}
.wa-fab__icon-wrap{
  width: 3.9rem;
  height: 3.9rem;
  border-radius: 999px;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  background: linear-gradient(135deg, #25D366, #1faa52);
  border: 1px solid rgba(255,255,255,.18);
  box-shadow: 0 18px 34px rgba(10,20,14,.24);
}
.wa-fab--hint .wa-fab__icon-wrap{
  animation: waPulse 1.35s ease-in-out 3;
}
.wa-fab__icon{ font-size: 2rem; line-height: 1; }
@keyframes waPulse{
  0%{ transform: scale(1); box-shadow: 0 18px 34px rgba(10,20,14,.24), 0 0 0 0 rgba(37,211,102,.36); }
  50%{ transform: scale(1.06); box-shadow: 0 18px 34px rgba(10,20,14,.24), 0 0 0 12px rgba(37,211,102,0); }
  100%{ transform: scale(1); box-shadow: 0 18px 34px rgba(10,20,14,.24), 0 0 0 0 rgba(37,211,102,0); }
}
@media (max-width: 768px){
  .wa-fab{ inset-inline-end: .95rem; bottom: .95rem; }
  .wa-fab__icon-wrap{ width: 3.5rem; height: 3.5rem; }
  .wa-fab__icon{ font-size: 1.8rem; }
  .wa-fab__label--visible{ padding: .72rem .95rem; font-size: .9rem; }
}

</style>
