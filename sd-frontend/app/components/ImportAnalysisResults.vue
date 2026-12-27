<template>
  <UCard v-if="analysisResults">
    <h2 class="font-display text-xl font-semibold text-highlighted">
      {{ $t('imports.analysisResults') }}
    </h2>

    <UAlert
      v-if="!totalItems"
      class="mt-4"
      color="warning"
      variant="soft"
      icon="i-lucide-triangle-alert"
      :title="$t('imports.noDataFound')"
      :description="$t('imports.noDataDescription')"
    />

    <template v-else>
      <p class="mt-1 text-sm text-toned">
        {{ $t('imports.reviewWhatWasFound') }}
      </p>

      <div class="mt-5 space-y-5">
        <section
          v-for="section in sections"
          :key="section.id"
        >
          <h3 class="text-sm font-medium text-highlighted">
            {{ section.title }}
          </h3>
          <ul class="mt-2 flex flex-wrap gap-2">
            <li
              v-for="item in section.items"
              :key="item.key"
              class="rounded-2xl bg-accented px-3 py-1 text-sm text-default wrap-anywhere"
            >
              {{ item.label }}
            </li>
          </ul>
        </section>
      </div>

      <p class="mt-6 text-sm text-toned">
        {{ $t('imports.nextStep') }}
      </p>
    </template>
  </UCard>
</template>

<script setup lang="ts">
import type { ImportAnalysis, KeyValue } from '~/types/domain'

const { t } = useI18n()

const props = defineProps<{
  analysisResults: ImportAnalysis | null
}>()

// Keys are only shown for entries without a name: they are ids internal to the other app
const withLabels = (items: KeyValue[] = [], unnamed = (key: string) => key) =>
  items.map(item => ({ key: item.key, label: item.value || unnamed(item.key) }))

const sections = computed(() => {
  const { aliases, members, categories, paymentModes } = props.analysisResults ?? {}
  return [
    {
      id: 'aliases',
      title: t('imports.aliasesFound', { count: aliases?.length ?? 0 }),
      items: withLabels(aliases),
    },
    {
      id: 'members',
      title: t('imports.usersFound', { count: members?.length ?? 0 }),
      items: withLabels(members),
    },
    {
      id: 'categories',
      title: t('imports.categoriesFound', { count: categories?.length ?? 0 }),
      items: withLabels(categories, key => t('imports.category', { key })),
    },
    {
      id: 'paymentModes',
      title: t('imports.paymentModesFound', { count: paymentModes?.length ?? 0 }),
      items: withLabels(paymentModes, key => t('imports.mode', { key })),
    },
  ].filter(section => section.items.length > 0)
})

const totalItems = computed(() =>
  sections.value.reduce((total, section) => total + section.items.length, 0))
</script>
