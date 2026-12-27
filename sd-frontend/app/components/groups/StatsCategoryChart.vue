<template>
  <UCard v-if="categoryBreakdown.length > 0">
    <h2 class="font-display text-xl font-semibold text-highlighted">
      {{ $t('stats.spendingByCategory') }}
    </h2>
    <!-- Every bar is labelled in text, so this needs neither a legend nor a chart library -->
    <ul class="mt-4 space-y-4">
      <li
        v-for="category in categories"
        :key="category.id"
      >
        <div class="flex flex-wrap items-baseline justify-between gap-x-3">
          <span class="min-w-0 text-highlighted wrap-break-word">{{ category.name }}</span>
          <span class="ms-auto flex items-baseline gap-2">
            <span class="font-semibold text-highlighted">{{ formatCurrency(category.amount) }}</span>
            <span class="min-w-9 text-right text-sm text-muted">{{ category.percentage }}</span>
          </span>
        </div>
        <div
          class="mt-1.5 h-2 overflow-hidden rounded-full bg-accented"
          aria-hidden="true"
        >
          <div
            class="h-full min-w-1 rounded-full bg-chart"
            :style="{ width: `${category.share * 100}%` }"
          />
        </div>
      </li>
    </ul>
  </UCard>
</template>

<script setup lang="ts">
import type { CategoryStat } from '~/types/domain'
import { formatCurrency } from '~/utils/currency'

interface Props {
  categoryBreakdown: CategoryStat[]
}
const props = defineProps<Props>()

const { locale } = useI18n()
const { getCategoryName } = useCategories()

// "0%" next to a real amount would look like a mistake
const formatShare = (share: number) => {
  const format = new Intl.NumberFormat(locale.value, { style: 'percent', maximumFractionDigits: 0 })
  return share > 0 && share < 0.01 ? `<${format.format(0.01)}` : format.format(share)
}

const categories = computed(() => {
  const total = props.categoryBreakdown.reduce((sum, category) => sum + Number(category.amount), 0)
  return props.categoryBreakdown
    .map((category) => {
      const amount = Number(category.amount)
      const share = total > 0 ? amount / total : 0
      const name = getCategoryName(Number(category.categoryId), category.categoryName)
      return { id: category.categoryId, name, amount, share, percentage: formatShare(share) }
    })
    .sort((a, b) => b.amount - a.amount)
})
</script>
