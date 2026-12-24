<template>
  <nav v-if="shown.length > 1" class="market-bar" :aria-label="t('markets.title')">
    <div v-if="!admin" class="market-bar__title rtl-text">
      <span class="h-2 w-2 rounded-full bg-[rgb(var(--primary))]" />
      {{ t('markets.title') }}
    </div>
    <div class="market-bar__list">
      <button
        v-for="m in shown"
        :key="m.code"
        type="button"
        class="market-card"
        :class="{ 'is-active': m.code === activeCode }"
        :aria-pressed="m.code === activeCode"
        @click="pick(m.code)"
      >
        <img v-if="m.flagUrl" :src="buildAssetUrl(m.flagUrl)" alt="" width="48" height="32" class="market-card__flag" />
        <span v-else class="market-card__flag market-card__flag--text keep-ltr">{{ m.code.toUpperCase() }}</span>
        <span class="market-card__name rtl-text">{{ locale === 'en' ? (m.nameEn || m.nameAr) : m.nameAr }}</span>
        <Icon v-if="m.isActive === false" name="mdi:eye-off-outline" class="text-base" :title="t('markets.hidden')" />
      </button>
    </div>
  </nav>
</template>

<script setup lang="ts">
const props = defineProps<{ admin?: boolean }>()
const { t, locale } = useI18n()
const route = useRoute()
const { buildAssetUrl } = useApi()
const { markets, adminMarkets, current, code, load, select } = useMarket()

const shown = computed(() => (props.admin ? adminMarkets.value : markets.value))
const activeCode = computed(() => (props.admin ? code.value : current.value?.code))

if (!props.admin) {
  await callOnce('markets', () => load())
  onMounted(() => load())
}

function pick(next: string) {
  if (next === activeCode.value) return
  // فلاتر الدولة السابقة (براند، قسم) ما تنطبق على الدولة الجديدة
  select(next, props.admin ? undefined : route.path)
}
</script>

<style scoped>
.market-bar__title{
  display:flex; align-items:center; gap:.5rem; margin-bottom:.6rem;
  font-size:.8rem; font-weight:900; color:rgb(var(--muted));
}
.market-bar__list{ display:flex; gap:.6rem; overflow-x:auto; padding:.25rem .1rem .5rem; scrollbar-width:none; }
.market-bar__list::-webkit-scrollbar{ display:none; }
.market-card{
  flex:1 0 auto; min-width:82px; display:flex; flex-direction:column; align-items:center; justify-content:center; gap:.5rem;
  padding:.8rem .7rem; border-radius:1.35rem; border:1px solid rgb(var(--border)/.88);
  background:linear-gradient(180deg, rgb(var(--surface-rgb)/.98), rgb(var(--surface-2-rgb)/.86));
  color:rgb(var(--text)); transition:transform .18s ease, border-color .18s ease, box-shadow .18s ease;
}
.market-card:hover{ transform:translateY(-2px); border-color:rgb(var(--primary)/.3); }
.market-card.is-active{ border-color:rgb(var(--primary)/.6); background:rgb(var(--primary)/.12); box-shadow:0 12px 28px rgb(var(--primary)/.14); }
.market-card__flag{ width:48px; height:32px; object-fit:cover; border-radius:.45rem; border:1px solid rgb(var(--border)/.9); }
.market-card__flag--text{ display:grid; place-items:center; font-size:.75rem; font-weight:900; background:rgb(var(--surface-2-rgb)); }
.market-card__name{ font-size:.8rem; font-weight:900; line-height:1.3; text-align:center; white-space:nowrap; }
@media (min-width:768px){
  .market-card{ flex-direction:row; gap:.75rem; padding:.8rem 1.1rem; }
  .market-card__name{ font-size:.95rem; }
}
</style>
