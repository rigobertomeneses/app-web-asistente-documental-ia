<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { AppButton, EmptyState } from '../components'

const { t } = useI18n()
const router = useRouter()
</script>

<template>
  <EmptyState icon="document" :title="t('notFound.title')" :description="t('notFound.body')">
    <AppButton variant="primary" icon-right="arrowRight" @click="router.push('/preguntar')">{{ t('notFound.back') }}</AppButton>
  </EmptyState>
</template>
