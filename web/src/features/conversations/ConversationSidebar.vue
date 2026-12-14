<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, useRouter } from 'vue-router'
import { AppButton, AppIcon, AppSkeleton } from '@/components'
import { errorMessage } from '@/i18n/errors'
import './i18n'
import { useConversationsStore } from './store'

const props = defineProps<{ activeId: number | null }>()
const emit = defineEmits<{ navigate: [] }>()

const { t } = useI18n()
const router = useRouter()
const store = useConversationsStore()

const confirmingId = ref<number | null>(null)
const deletingId = ref<number | null>(null)
const deleteError = ref<string | null>(null)

onMounted(() => {
  if (!store.loaded) store.load()
})

function startNew(): void {
  emit('navigate')
  router.push({ name: 'ask' })
}

async function confirmDelete(id: number): Promise<void> {
  deletingId.value = id
  deleteError.value = null
  try {
    await store.remove(id)
    confirmingId.value = null
    if (props.activeId === id) router.push({ name: 'ask' })
  } catch (thrown) {
    deleteError.value = `${t('conversations.deleteError')} ${errorMessage(thrown)}`
  } finally {
    deletingId.value = null
  }
}
</script>

<template>
  <aside class="flex h-full min-h-0 flex-col gap-4 border-r border-border bg-surface px-4 pt-5" :aria-label="t('conversations.title')">
    <AppButton variant="primary" size="lg" icon="plus" block @click="startNew">{{ t('conversations.new') }}</AppButton>

    <label class="relative block">
      <span class="sr-only">{{ t('conversations.searchLabel') }}</span>
      <AppIcon name="search" :size="16" class="pointer-events-none absolute top-1/2 left-3 -translate-y-1/2 text-faint" />
      <input
        v-model="store.query"
        type="search"
        :placeholder="t('conversations.search')"
        class="h-10 w-full rounded-lg border border-border bg-surface-2 pr-3 pl-9 text-[13.5px] text-text placeholder:text-faint"
      />
    </label>

    <div class="-mx-1 min-h-0 flex-1 overflow-y-auto px-1 pb-4">
      <AppSkeleton v-if="store.loading && !store.loaded" :lines="5" height="14px" class="px-2 pt-2" />

      <p v-else-if="store.error && !store.loaded" role="alert" class="px-2 text-[13px] text-bad">
        {{ t('conversations.loadError') }} {{ errorMessage(store.error) }}
        <button type="button" class="ml-1 font-medium text-primary underline" @click="store.load()">{{ t('states.retry') }}</button>
      </p>

      <p v-else-if="store.items.length === 0" class="px-2 text-[13px] text-muted">{{ t('conversations.empty') }}</p>

      <p v-else-if="store.groups.length === 0" class="px-2 text-[13px] text-muted">
        {{ t('conversations.noMatch', { query: store.query }) }}
      </p>

      <template v-else>
        <section v-for="group in store.groups" :key="group.key" class="mb-3">
          <h3 class="px-2 pt-1 pb-1.5 font-sans text-[11.5px] font-semibold tracking-wider text-faint uppercase">
            {{ t(`conversations.groups.${group.key}`) }}
          </h3>
          <ul class="flex flex-col gap-0.5">
            <li v-for="item in group.items" :key="item.id" class="group relative">
              <div
                v-if="confirmingId === item.id"
                class="flex flex-col gap-2 rounded-lg border border-bad bg-bad-soft px-3 py-2 text-[13px]"
                role="group"
                :aria-label="t('conversations.confirmDelete')"
              >
                <span class="text-text">{{ t('conversations.confirmDelete') }}</span>
                <div class="flex gap-2">
                  <AppButton size="sm" variant="danger" :loading="deletingId === item.id" @click="confirmDelete(item.id)">
                    {{ t('conversations.confirm') }}
                  </AppButton>
                  <AppButton size="sm" variant="ghost" @click="confirmingId = null">{{ t('conversations.cancel') }}</AppButton>
                </div>
              </div>
              <template v-else>
                <RouterLink
                  :to="{ name: 'conversation', params: { id: item.id } }"
                  class="block truncate rounded-lg border-l-[3px] py-2 pr-9 pl-3 text-[14px] transition"
                  :class="
                    activeId === item.id
                      ? 'border-primary bg-surface-2 font-medium text-text'
                      : 'border-transparent text-text hover:bg-surface-2'
                  "
                  :aria-current="activeId === item.id ? 'page' : undefined"
                  :title="item.title"
                  @click="emit('navigate')"
                >
                  {{ item.title }}
                </RouterLink>
                <button
                  type="button"
                  class="absolute top-1/2 right-1.5 grid size-7 -translate-y-1/2 place-items-center rounded-md text-faint opacity-0 transition group-hover:opacity-100 hover:bg-bad-soft hover:text-bad focus-visible:opacity-100"
                  :aria-label="t('conversations.delete', { title: item.title })"
                  :title="t('conversations.delete', { title: item.title })"
                  @click="confirmingId = item.id"
                >
                  <AppIcon name="trash" :size="15" />
                </button>
              </template>
            </li>
          </ul>
        </section>
        <p v-if="store.total > store.items.length" class="px-2 text-[12px] text-faint">
          {{ t('conversations.showing', { shown: store.items.length, total: store.total }) }}
        </p>
      </template>
      <p v-if="deleteError" role="alert" class="px-2 pt-2 text-[13px] text-bad">{{ deleteError }}</p>
    </div>
  </aside>
</template>
