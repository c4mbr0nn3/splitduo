<template>
  <UCard>
    <dl class="flex flex-wrap gap-x-10 gap-y-4 sm:gap-x-16">
      <div class="flex-auto sm:flex-none">
        <dt class="text-sm text-toned">
          {{ $t('stats.groupTotal') }}
        </dt>
        <dd class="mt-1 font-display text-2xl sm:text-3xl font-semibold tracking-tight text-highlighted">
          {{ formatCurrency(groupTotal) }}
        </dd>
      </div>
      <div class="flex-auto sm:flex-none">
        <dt class="text-sm text-toned">
          {{ $t('stats.expenseCount') }}
        </dt>
        <dd class="mt-1 font-display text-2xl sm:text-3xl font-semibold tracking-tight text-highlighted">
          {{ expenseCount }}
        </dd>
      </div>
    </dl>
  </UCard>
</template>

<script setup lang="ts">
import { formatCurrency } from '~/utils/currency'

// expenseCount = number of expense records (plain integer, not currency)
// groupTotal = summed currency amount of all expenses
interface Props {
  expenseCount?: number
  groupTotal?: number
  isAliasMode?: boolean
}
withDefaults(defineProps<Props>(), {
  expenseCount: 0,
  groupTotal: 0,
  isAliasMode: false,
})
</script>
