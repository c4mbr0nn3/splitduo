<template>
  <section>
    <!-- Lead total: the first thing to read on the page -->
    <template v-if="lead">
      <div
        v-if="groups > 0"
        class="mb-5 flex items-baseline justify-between gap-3 text-sm"
      >
        <h2 class="min-w-0 font-medium text-toned">
          {{ label }}
        </h2>
        <span class="shrink-0 text-muted">{{ groupsLabel }}</span>
      </div>
      <p class="text-base font-medium text-toned">
        {{ statement }}
      </p>
      <p
        class="font-display mt-1 text-[length:min(2.25rem,11vw)] leading-tight whitespace-nowrap sm:text-5xl font-semibold tracking-tight"
        :class="balanceTone(net)"
      >
        {{ netAmount }}
      </p>
    </template>

    <!-- Second total: same facts, one compact row -->
    <div
      v-else
      class="flex flex-wrap items-baseline-last justify-between gap-x-4"
    >
      <div class="min-w-0">
        <h2 class="text-sm font-medium text-toned">
          {{ label }}
          <span class="font-normal text-muted">({{ groups }})</span>
        </h2>
        <p class="mt-0.5 font-medium text-highlighted">
          {{ statement }}
        </p>
      </div>
      <p
        class="shrink-0 font-display text-2xl font-semibold tracking-tight"
        :class="balanceTone(net)"
      >
        {{ netAmount }}
      </p>
    </div>

    <!-- With only one side the breakdown would just repeat the net figure -->
    <dl
      v-if="youOwe > 0 && youreOwed > 0"
      class="flex flex-wrap gap-x-6 gap-y-1 text-sm"
      :class="lead ? 'mt-4' : 'mt-2'"
    >
      <div class="flex gap-1.5">
        <dt class="text-muted">
          {{ $t('balance.youreOwed') }}
        </dt>
        <dd class="font-medium text-default">
          {{ formatCurrency(youreOwed) }}
        </dd>
      </div>
      <div class="flex gap-1.5">
        <dt class="text-muted">
          {{ $t('balance.youOwe') }}
        </dt>
        <dd class="font-medium text-default">
          {{ formatCurrency(youOwe) }}
        </dd>
      </div>
    </dl>
  </section>
</template>

<script setup lang="ts">
import { balanceTone } from '~/utils/balanceTone'
import { formatCurrency, formatSignedCurrency } from '~/utils/currency'

const { t } = useI18n()

interface Props {
  label: string
  groups: number
  youOwe: number
  youreOwed: number
  lead?: boolean
}

const props = withDefaults(defineProps<Props>(), { lead: false })

// Rounded to cents, so float noise never shows a sign in front of €0.00
const net = computed(() => Math.round((props.youreOwed - props.youOwe) * 100) / 100)

const statement = computed(() => {
  if (net.value > 0) return t('balance.youreOwed')
  if (net.value < 0) return t('balance.youOwe')
  return t('balance.settled')
})

const netAmount = computed(() => formatSignedCurrency(net.value))

const groupsLabel = computed(() => t('dashboard.groupsCount', { count: props.groups }, props.groups))
</script>
