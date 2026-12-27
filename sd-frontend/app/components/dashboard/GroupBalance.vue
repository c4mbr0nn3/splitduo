<template>
  <span class="block shrink-0 text-right">
    <template v-if="balance !== 0">
      <span
        class="block font-semibold tabular-nums"
        :class="balanceTone(balance)"
      >{{ formatSignedCurrency(balance) }}</span>
      <span class="block text-sm font-normal text-muted">
        {{ balance > 0 ? $t('balance.youreOwed') : $t('balance.youOwe') }}
      </span>
    </template>
    <span
      v-else
      class="block text-sm/6 font-normal text-muted"
    >{{ $t('balance.settled') }}</span>
  </span>
</template>

<script setup lang="ts">
import type { Group } from '~/types/domain'
import { balanceTone } from '~/utils/balanceTone'
import { formatSignedCurrency } from '~/utils/currency'

const props = defineProps<{
  netBalance: Group['netBalance']
}>()

const balance = computed(() => Math.round(Number(props.netBalance) * 100) / 100 || 0)
</script>
