<template>
  <div class="store-cards">
    <button
      v-for="m in stores"
      :key="m.code"
      type="button"
      class="store-card"
      :class="{ 'is-active': m.code === activeCode }"
      :aria-current="m.code === activeCode ? 'true' : undefined"
      :aria-label="`${storeName(m)} - ${marketName(m)}`"
      @click="$emit('pick', m)"
    >
      <img v-if="m.coverUrl" :src="buildAssetUrl(m.coverUrl)" alt="" width="800" height="500" class="store-card__cover" />
      <span class="store-card__shade" />
      <img v-if="m.flagUrl" :src="buildAssetUrl(m.flagUrl)" alt="" width="54" height="36" class="store-card__flag" />
      <span v-if="m.code === activeCode" class="store-card__check"><Icon name="mdi:check" /></span>
      <!-- الإدارة فقط تستلم المتاجر المخفية -->
      <span v-else-if="m.isActive === false" class="store-card__hidden"><Icon name="mdi:eye-off-outline" /> {{ t('markets.hidden') }}</span>
      <span class="store-card__text">
        <b class="keep-ltr">{{ storeName(m) }}</b>
        <small v-if="m.storeName" class="rtl-text">{{ marketName(m) }}</small>
      </span>
    </button>
  </div>
</template>

<script setup lang="ts">
import type { Market } from '~/composables/useMarket'

defineProps<{ stores: Market[]; activeCode?: string }>()
defineEmits<{ pick: [market: Market] }>()
const { buildAssetUrl } = useApi()
const { t } = useI18n()
const { storeName, marketName } = useMarket()
</script>

<style scoped>
.store-cards{ display:grid; gap:.85rem; grid-template-columns:repeat(auto-fit, minmax(min(100%, 230px), 1fr)); }
.store-card{
  position:relative; display:block; overflow:hidden; aspect-ratio:16/9; border-radius:1.6rem; text-align:start; isolation:isolate;
  border:2px solid rgb(var(--border)/.9); background:linear-gradient(135deg, rgb(var(--primary)/.75), rgb(var(--primary)/.35));
  box-shadow:0 16px 38px rgba(0,0,0,.14); transition:transform .2s ease, border-color .2s ease, box-shadow .2s ease;
}
.store-card:hover{ transform:translateY(-3px); border-color:rgb(var(--primary)/.55); }
.store-card:focus-visible{ outline:3px solid rgb(var(--primary)); outline-offset:2px; }
.store-card.is-active{ border-color:rgb(var(--primary)); box-shadow:0 18px 42px rgb(var(--primary)/.28); }
.store-card__cover{ position:absolute; inset:0; width:100%; height:100%; object-fit:cover; }
.store-card__shade{ position:absolute; inset:0; background:linear-gradient(180deg, transparent 38%, rgba(8,6,20,.78)); }
.store-card__flag{ position:absolute; top:.8rem; inset-inline-start:.8rem; width:46px; height:31px; object-fit:cover; border-radius:.5rem; border:2px solid rgba(255,255,255,.9); box-shadow:0 6px 16px rgba(0,0,0,.28); }
.store-card__check{ position:absolute; top:.8rem; inset-inline-end:.8rem; display:grid; place-items:center; width:30px; height:30px; border-radius:999px; background:rgb(var(--primary)); color:#fff; }
.store-card__hidden{ position:absolute; top:.8rem; inset-inline-end:.8rem; display:flex; align-items:center; gap:.3rem; padding:.25rem .65rem; border-radius:999px; background:rgba(8,6,20,.75); color:#fff; font-size:.78rem; font-weight:800; }
.store-card__text{ position:absolute; inset-inline:1rem; bottom:.8rem; display:grid; gap:.1rem; color:#fff; text-shadow:0 2px 10px rgba(0,0,0,.45); }
.store-card__text b{ font-size:1.25rem; font-weight:900; line-height:1.25; text-align:start; }
.store-card__text small{ font-size:.86rem; font-weight:700; opacity:.92; }
@media (max-width:560px){ .store-card{ aspect-ratio:2/1; } }
</style>
