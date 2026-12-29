<template>
  <!-- شريط المتاجر بلوحة الإدارة: كل ما تحته يخص المتجر المختار -->
  <nav v-if="adminMarkets.length > 1" class="market-bar" aria-label="المتاجر">
    <button
      v-for="m in adminMarkets"
      :key="m.code"
      type="button"
      class="market-card"
      :class="{ 'is-active': m.code === code }"
      :aria-pressed="m.code === code"
      @click="m.code !== code && select(m.code)"
    >
      <img v-if="m.flagUrl" :src="buildAssetUrl(m.flagUrl)" alt="" width="48" height="32" class="market-card__flag" />
      <span v-else class="market-card__flag market-card__flag--text keep-ltr">{{ m.code.toUpperCase() }}</span>
      <span class="market-card__name">
        <span class="keep-ltr">{{ storeName(m) }}</span>
        <small v-if="m.storeName" class="rtl-text">{{ marketName(m) }}</small>
      </span>
      <Icon v-if="m.isActive === false" name="mdi:eye-off-outline" class="text-base" title="مخفي عن الزبائن" />
    </button>
  </nav>
</template>

<script setup lang="ts">
const { buildAssetUrl } = useApi()
const { adminMarkets, code, select, storeName, marketName } = useMarket()
</script>

<style scoped>
.market-bar{ display:flex; gap:.6rem; overflow-x:auto; padding:.25rem .1rem .5rem; scrollbar-width:none; }
.market-bar::-webkit-scrollbar{ display:none; }
.market-card{
  flex:1 0 auto; min-width:82px; display:flex; align-items:center; justify-content:center; gap:.65rem;
  padding:.75rem .9rem; border-radius:1.35rem; border:1px solid rgb(var(--border)/.88);
  background:linear-gradient(180deg, rgb(var(--surface-rgb)/.98), rgb(var(--surface-2-rgb)/.86));
  color:rgb(var(--text)); transition:border-color .18s ease, box-shadow .18s ease;
}
.market-card:hover{ border-color:rgb(var(--primary)/.3); }
.market-card.is-active{ border-color:rgb(var(--primary)/.6); background:rgb(var(--primary)/.12); box-shadow:0 12px 28px rgb(var(--primary)/.14); }
.market-card__flag{ width:48px; height:32px; object-fit:cover; border-radius:.45rem; border:1px solid rgb(var(--border)/.9); }
.market-card__flag--text{ display:grid; place-items:center; font-size:.75rem; font-weight:900; background:rgb(var(--surface-2-rgb)); }
.market-card__name{ display:grid; font-size:.9rem; font-weight:900; line-height:1.35; white-space:nowrap; text-align:start; }
.market-card__name small{ font-size:.74rem; font-weight:700; color:rgb(var(--muted)); }
</style>
