<template>
  <span v-if="current" class="store-switch-wrap">
    <button type="button" class="store-switch" :disabled="markets.length < 2" aria-haspopup="dialog" :aria-expanded="open" :aria-label="`${t('markets.change')}: ${storeName(current)}`" @click="open = true">
      <img v-if="current.flagUrl" :src="buildAssetUrl(current.flagUrl)" alt="" width="30" height="20" class="store-switch__flag" />
      <span class="store-switch__name keep-ltr">{{ storeName(current) }}</span>
      <Icon v-if="markets.length > 1" name="mdi:chevron-down" class="text-lg shrink-0" />
    </button>
    <Teleport to="body">
      <div v-if="open" class="store-sheet" role="dialog" aria-modal="true" :aria-label="t('markets.title')" @keydown.esc="open = false">
        <div class="store-sheet__back" @click="open = false" />
        <div class="store-sheet__panel">
          <div class="mb-4 flex items-start justify-between gap-3">
            <div>
              <div class="text-xl font-black rtl-text">{{ t('markets.title') }}</div>
              <div class="mt-1 text-sm text-muted rtl-text">{{ t('markets.hint') }}</div>
            </div>
            <button ref="closer" type="button" class="grid h-10 w-10 shrink-0 place-items-center rounded-full border border-app bg-surface" :aria-label="t('markets.close')" @click="open = false">
              <Icon name="mdi:close" class="text-xl" />
            </button>
          </div>
          <StoreCards :stores="markets" :active-code="current.code" @pick="pick" />
        </div>
      </div>
    </Teleport>
  </span>
</template>

<script setup lang="ts">
import type { Market } from '~/composables/useMarket'

const { t } = useI18n()
const route = useRoute()
const { buildAssetUrl } = useApi()
const { markets, current, storeName, select } = useMarket()
const open = ref(false)
const closer = ref<HTMLButtonElement | null>(null)

watch(open, (v) => {
  document.body.style.overflow = v ? 'hidden' : ''
  if (v) nextTick(() => closer.value?.focus())
})
onBeforeUnmount(() => { if (open.value) document.body.style.overflow = '' })

/** صفحات الحساب والسلة موحدة فنبقى بيها، وصفحات المتجر ترجع لبداية المتجر الجديد */
function pick(m: Market) {
  open.value = false
  if (m.code === current.value?.code) return
  const shared = /^\/(cart|account|orders|favorites|notifications|my-coupons|contact|terms|privacy|referral)(\/|$)/.test(route.path)
  select(m.code, shared ? route.fullPath : ['/products', '/brands', '/packages'].includes(route.path) ? route.path : '/')
}
</script>

<style scoped>
.store-switch-wrap{ display:inline-flex; min-width:0; }
.store-switch{
  flex:1; display:inline-flex; align-items:center; justify-content:center; gap:.5rem; min-width:0; max-width:100%; min-height:2.45rem; padding:0 .8rem; border-radius:999px;
  border:1px solid rgb(var(--border)/.84); background:rgb(var(--surface-rgb)/.62); color:rgb(var(--text-strong)); font-weight:900; font-size:.92rem;
  transition:border-color .18s ease, background .18s ease;
}
.store-switch:hover:not(:disabled){ border-color:rgb(var(--primary)/.48); background:rgb(var(--primary)/.09); }
.store-switch__flag{ width:28px; height:19px; flex:0 0 auto; object-fit:cover; border-radius:.3rem; border:1px solid rgb(var(--border)); }
.store-switch__name{ overflow:hidden; text-overflow:ellipsis; white-space:nowrap; }
.store-sheet{ position:fixed; inset:0; z-index:130; display:grid; place-items:center; padding:1rem; overflow-y:auto; }
.store-sheet__back{ position:fixed; inset:0; background:rgba(5,5,14,.6); backdrop-filter:blur(6px); }
.store-sheet__panel{ position:relative; width:min(100%, 860px); border-radius:2rem; border:1px solid rgb(var(--border)); background:rgb(var(--bg)); padding:1.25rem; box-shadow:0 40px 90px rgba(0,0,0,.35); }
@media (max-width:640px){
  .store-sheet{ place-items:end stretch; padding:0; }
  .store-sheet__panel{ border-radius:1.8rem 1.8rem 0 0; max-height:92dvh; overflow-y:auto; padding-bottom:calc(1.25rem + env(safe-area-inset-bottom)); }
}
</style>
