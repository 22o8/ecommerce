<template>
  <LegalPage :title="t('terms')" :doc="termsDoc" />
</template>

<script setup lang="ts">
import { termsDoc } from '~/data/legal'
const { t } = useI18n()
</script>
