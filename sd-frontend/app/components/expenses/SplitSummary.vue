<template>
  <div v-if="hasAmount">
    <!-- The bar is hidden from screen readers: the rows and the message say the same in words -->
    <div aria-hidden="true">
      <!-- Too much is assigned: a ruler over the bar is solid up to the total and dashed
           beyond it. It stays off the parts themselves, which carry names. -->
      <div
        v-if="excess > 0"
        class="mb-1 text-xs font-medium text-highlighted"
      >
        <span
          class="block min-w-min text-end whitespace-nowrap"
          :style="{ width: `${totalPosition}%` }"
        >100%</span>
        <div class="flex h-2 items-center">
          <div
            class="flex h-full items-center border-e-2 border-current"
            :style="{ width: `${totalPosition}%` }"
          >
            <div class="flex-1 border-t-2 border-current" />
          </div>
          <div class="flex-1 border-t-2 border-dashed border-current" />
        </div>
      </div>
      <div class="flex gap-1">
        <UiShareBar
          v-if="assigned > 0"
          :segments="segments"
          size="lg"
          class="min-w-0"
          :style="{ flex: `${assigned} 1 0` }"
        />
        <!-- An empty outline, so it cannot be taken for the neutral share of someone who left -->
        <div
          v-if="missing > 0"
          class="h-12 min-w-2 rounded-xl border-2 border-dashed border-field"
          :style="{ flex: `${missing} 1 0` }"
        />
      </div>
    </div>

    <!-- Two elements, because assistive technology announces an alert when it is added -->
    <p
      v-if="refused"
      :id="messageId"
      role="alert"
      class="mt-1.5 text-sm font-medium text-error"
    >
      {{ message.text }}
    </p>
    <p
      v-else
      :id="messageId"
      role="status"
      class="mt-1.5 text-sm font-medium"
      :class="message.tone"
    >
      {{ message.text }}
    </p>
  </div>
</template>

<script setup lang="ts">
import type { ShareSegment } from '~/components/ui/ShareBar.vue'
import { formatAmount, formatCurrency, fromMillis } from '~/utils/currency'

interface Props {
  /** Everyone's share, in the unit of `total` */
  segments: ShareSegment[]
  /** What the shares have to add up to: the amount in millis, or 100 for percentages */
  total: number
  percentage?: boolean
  /** Nothing is shown without an amount, as there is nothing to divide yet */
  hasAmount?: boolean
  /** A problem that the difference to the total does not explain; replaces the message */
  error?: string | null
  /** Saving was just refused because of the split: the message becomes an alert */
  refused?: boolean
  /** Id of the message, for the fields it describes */
  messageId?: string
}
const props = withDefaults(defineProps<Props>(), {
  error: null,
  messageId: undefined,
})

const { t } = useI18n()

const assigned = computed(() => props.segments.reduce((sum, segment) => sum + segment.amount, 0))

// Percentages are decimals, so a difference below their second decimal is float noise
const difference = computed(() => {
  const value = props.total - assigned.value
  return Math.abs(value) < 0.01 ? 0 : value
})
const missing = computed(() => Math.max(difference.value, 0))
const excess = computed(() => Math.max(-difference.value, 0))

// The bar is as long as what is assigned, so the total falls somewhere inside it
const totalPosition = computed(() => props.total / assigned.value * 100)

const message = computed(() => {
  if (props.error) return { text: props.error, tone: 'text-error' }
  if (difference.value === 0) return { text: t('expenses.splitsBalanced'), tone: 'text-success' }

  const value = formatDifference(Math.abs(difference.value))
  return excess.value > 0
    ? { text: t('expenses.splitExcess', { value }), tone: 'text-error' }
    : { text: t('expenses.splitMissing', { value }), tone: 'text-warning' }
})

// Shares are exact to a tenth of a cent. That detail only matters when it is all that is left.
const formatDifference = (value: number): string => {
  if (props.percentage) return `${formatAmount(value)}%`
  return formatCurrency(fromMillis(value), { fullPrecision: value < 10 })
}
</script>
