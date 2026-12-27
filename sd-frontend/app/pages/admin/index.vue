<template>
  <div class="mx-auto w-full max-w-3xl py-6 sm:py-8">
    <UiCardHeader
      size="lg"
      :title="$t('admin.title')"
      class="mb-6"
    >
      <template #actions>
        <UBadge
          color="neutral"
          variant="soft"
          class="mt-2 shrink-0"
        >
          v{{ appVersion }}
        </UBadge>
      </template>
    </UiCardHeader>

    <!-- Rows run edge to edge, so the panel has no padding of its own -->
    <UCard :ui="{ body: 'p-0 sm:p-0' }">
      <ul class="divide-y divide-default">
        <li
          v-for="card in adminCards"
          :key="card.to"
          class="@container transition-colors first:rounded-t-3xl last:rounded-b-3xl hover:bg-muted"
        >
          <NuxtLink
            :to="card.to"
            class="flex min-h-16 items-center gap-4 rounded-3xl px-4 py-4 focus-visible:-outline-offset-2 sm:px-6"
          >
            <!-- With enlarged text the words need the room more than the icons do -->
            <UIcon
              :name="card.icon"
              class="size-5 shrink-0 text-toned @max-[16rem]:hidden"
            />
            <div class="min-w-0 flex-1">
              <h2 class="font-semibold text-highlighted">
                {{ $t(card.titleKey) }}
              </h2>
              <p class="mt-0.5 text-sm text-toned">
                {{ $t(card.subtitleKey) }}
              </p>
            </div>
            <UIcon
              name="i-lucide-chevron-right"
              class="size-5 shrink-0 text-muted @max-[16rem]:hidden"
            />
          </NuxtLink>
        </li>
      </ul>
    </UCard>
  </div>
</template>

<script setup lang="ts">
const { t } = useI18n()

const appVersion = computed(() => useRuntimeConfig().public.appVersion)

definePageMeta({
  middleware: ['auth', 'admin'],
  layout: 'default',
})

const adminCards = [
  {
    to: '/admin/users',
    icon: 'i-lucide-users',
    titleKey: 'admin.users',
    subtitleKey: 'admin.usersCardSubtitle',
  },
  {
    to: '/admin/ai',
    icon: 'i-lucide-sparkles',
    titleKey: 'admin.aiCardTitle',
    subtitleKey: 'admin.aiCardSubtitle',
  },
] as const

useHead({
  title: computed(() => t('admin.title')),
})
</script>
