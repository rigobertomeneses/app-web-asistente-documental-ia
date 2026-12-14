<script setup lang="ts">
import { onMounted } from 'vue'
import { RouterView } from 'vue-router'
import { useAuthStore } from '../features/auth/store'
import AppTopNav from './AppTopNav.vue'

const auth = useAuthStore()

// Refresh name and role once per load. A 401 ends the session through the HTTP client; a network
// error keeps the stored session (the pages show their own error state).
onMounted(() => {
  auth.refreshMe().catch(() => undefined)
})
</script>

<template>
  <div class="flex h-dvh flex-col">
    <AppTopNav />
    <main class="min-h-0 flex-1 overflow-auto">
      <RouterView />
    </main>
  </div>
</template>
