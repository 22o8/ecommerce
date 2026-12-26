<template>
  <span v-if="store" class="inline-flex w-fit max-w-full items-center gap-1.5 rounded-full border border-app bg-surface-2 px-2.5 py-1 text-xs font-bold">
    <img v-if="store.flagUrl" :src="buildAssetUrl(store.flagUrl)" alt="" width="20" height="14" class="h-3.5 w-5 rounded-sm object-cover" />
    <span class="truncate keep-ltr">{{ storeName(store) }}</span>
  </span>
</template>

<script setup lang="ts">
/** يوضح المنتج من أي متجر، بالأماكن المشتركة مثل السلة والطلبات */
const props = defineProps<{ market?: string | null }>()
const { buildAssetUrl } = useApi()
const { markets, storeName } = useMarket()
const store = computed(() => (markets.value.length > 1 && props.market ? markets.value.find((m) => m.code === props.market) : undefined))
</script>
