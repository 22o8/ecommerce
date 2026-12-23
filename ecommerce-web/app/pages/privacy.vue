<template>
  <LegalPage :title="t('privacy')" :doc="privacyDoc" />
</template>

<script setup lang="ts">
import { privacyDoc } from '~/data/legal'
const { t } = useI18n()
</script>
