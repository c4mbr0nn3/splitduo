<template>
  <UCard v-if="monthlyBreakdown.length > 0">
    <h2 class="font-display text-xl font-semibold text-highlighted">
      {{ $t('stats.monthlySpending') }}
    </h2>
    <!-- The chart library brings its own tooltip colors; these replace them in both themes.
         Important, because its stylesheet sits outside the cascade layers. -->
    <apexchart
      class="mt-2 -mx-2 [&_.apexcharts-tooltip]:[--apx-tt-bg:var(--sd-raised)]! [&_.apexcharts-tooltip]:[--apx-tt-border:var(--ui-border)]! [&_.apexcharts-tooltip]:[--apx-tt-color:var(--ui-text-highlighted)]! [&_.apexcharts-tooltip]:[--apx-tt-color-muted:var(--ui-text-muted)]!"
      type="bar"
      :options="chartOptions"
      :series="series"
      :height="isLabelled ? 180 : 280"
    />
  </UCard>
</template>

<script setup lang="ts">
import type { MonthlyStat } from '~/types/domain'
import { formatCurrency } from '~/utils/currency'
import { escapeHtml } from '~/utils/html'

const { t, locale } = useI18n()

interface Props {
  monthlyBreakdown: MonthlyStat[]
}
const props = defineProps<Props>()

const { chartTheme } = useChartTheme()

// More columns than this leave no room on a phone for an amount above each one
const MAX_LABELLED_MONTHS = 3

// With the amount above every column, an axis and grid would only repeat it,
// and a few columns need less height to compare
const isLabelled = computed(() => props.monthlyBreakdown.length <= MAX_LABELLED_MONTHS)

const series = computed(() => {
  // Access locale to re-evaluate on language switch
  void locale.value
  return [{
    name: t('stats.spending'),
    data: props.monthlyBreakdown.map(m => Number(m.amount)),
  }]
})

const formatAxisAmount = (amount: number) => new Intl.NumberFormat(locale.value, {
  style: 'currency',
  currency: 'EUR',
  notation: 'compact',
  minimumFractionDigits: 0,
  maximumFractionDigits: 2,
}).format(amount)

const chartOptions = computed(() => {
  const { mode, markColor, labelColor, gridColor, fontFamily, fontSize } = chartTheme.value
  const labelStyle = { colors: labelColor, fontSize, fontFamily }
  const monthCount = props.monthlyBreakdown.length
  return {
    xaxis: {
      categories: props.monthlyBreakdown.map(m =>
        new Date(Number(m.year), Number(m.month) - 1).toLocaleDateString(locale.value, { month: 'short', year: '2-digit' }),
      ),
      tickAmount: Math.min(monthCount, 12),
      labels: { rotate: -45, hideOverlappingLabels: true, trim: true, style: labelStyle },
      axisBorder: { color: gridColor },
      axisTicks: { show: false },
    },
    yaxis: {
      show: !isLabelled.value,
      min: 0,
      // Room for the amount above the tallest column
      max: isLabelled.value ? (highest: number) => highest * 1.15 : undefined,
      labels: { style: labelStyle, formatter: formatAxisAmount },
    },
    grid: { show: !isLabelled.value, borderColor: gridColor },
    colors: [markColor],
    fill: { opacity: 1 },
    theme: { mode },
    chart: { background: 'transparent', foreColor: labelColor, fontFamily, toolbar: { show: false } },
    plotOptions: {
      bar: {
        borderRadius: 6,
        borderRadiusApplication: 'end',
        // A share of the slot, so a group's first month is a column rather than a wall
        columnWidth: `${Math.min(60, monthCount * 12)}%`,
        dataLabels: { position: 'top' },
      },
    },
    dataLabels: {
      enabled: isLabelled.value,
      formatter: (val: number) => formatCurrency(val),
      offsetY: -22,
      style: { colors: [labelColor], fontSize, fontFamily, fontWeight: 600 },
    },
    tooltip: {
      x: { formatter: (val: string | number) => escapeHtml(val) },
      y: { formatter: (val: number) => formatCurrency(val) },
    },
  }
})
</script>
