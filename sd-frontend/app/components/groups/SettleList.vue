<template>
  <div class="space-y-6">
    <!-- Your settlements -->
    <div v-if="yourSuggestions.length">
      <h2 class="text-base font-semibold text-highlighted mb-3">
        {{ $t('settle.yourSettlements') }}
      </h2>
      <div class="space-y-2">
        <component
          :is="suggestionTag"
          v-for="item in yourSuggestions"
          :key="item.key"
          v-bind="linkProps(item.link)"
          class="block"
        >
          <UCard
            variant="soft"
            :ui="{ body: 'p-3' }"
          >
            <div class="flex items-center gap-3">
              <div
                class="w-10 h-10 rounded-full flex items-center justify-center shrink-0"
                :class="item.isOutgoing ? 'bg-warning/10' : 'bg-success/10'"
              >
                <UIcon
                  :name="item.isOutgoing ? 'i-lucide-trending-down' : 'i-lucide-trending-up'"
                  class="w-5 h-5"
                  :class="item.isOutgoing ? 'text-warning' : 'text-success'"
                />
              </div>
              <div class="flex-1 min-w-0">
                <p class="text-sm text-muted">
                  {{ item.isOutgoing ? $t('settle.youOweLabel') : $t('settle.owedToYou') }}
                </p>
                <div class="flex items-center gap-2 flex-wrap">
                  <span class="font-semibold text-highlighted truncate">{{ item.fromLabel }}</span>
                  <UIcon
                    name="i-lucide-arrow-right"
                    class="w-4 h-4 text-dimmed shrink-0"
                  />
                  <span class="font-semibold text-highlighted truncate">{{ item.toLabel }}</span>
                </div>
              </div>
              <p
                class="font-bold text-lg sd-tabular shrink-0"
                :class="item.isOutgoing ? 'text-warning' : 'text-success'"
              >
                {{ formatCurrency(item.amount) }}
              </p>
            </div>
          </UCard>
        </component>
      </div>
    </div>

    <!-- Other settlements -->
    <div v-if="otherSuggestions.length">
      <h2 class="text-base font-semibold text-highlighted mb-3">
        {{ $t('settle.otherSettlements') }}
      </h2>
      <div class="space-y-2">
        <component
          :is="suggestionTag"
          v-for="item in otherSuggestions"
          :key="item.key"
          v-bind="linkProps(item.link)"
          class="block"
        >
          <UCard
            variant="soft"
            :ui="{ body: 'p-3' }"
          >
            <div class="flex items-center gap-3">
              <div class="w-10 h-10 rounded-full bg-elevated flex items-center justify-center shrink-0">
                <UIcon
                  name="i-lucide-arrow-right-left"
                  class="w-5 h-5 text-dimmed"
                />
              </div>
              <div class="flex-1 min-w-0">
                <div class="flex items-center gap-2 flex-wrap">
                  <span class="font-semibold text-highlighted truncate">{{ item.fromLabel }}</span>
                  <UIcon
                    name="i-lucide-arrow-right"
                    class="w-4 h-4 text-dimmed shrink-0"
                  />
                  <span class="font-semibold text-highlighted truncate">{{ item.toLabel }}</span>
                </div>
              </div>
              <p class="font-bold text-lg text-highlighted sd-tabular shrink-0">
                {{ formatCurrency(item.amount) }}
              </p>
            </div>
          </UCard>
        </component>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import type { BalanceSuggestion, AliasSettlementSuggestion } from '~/types/domain'
import { formatCurrency } from '~/utils/currency'

interface Props {
  groupId: string
  suggestions: BalanceSuggestion[] | AliasSettlementSuggestion[]
  currentUserId: string
  isAliasMode: boolean
  currentAliasId?: string | null
  userMap?: Record<string, { firstName: string, lastName?: string | null }>
}

const props = withDefaults(defineProps<Props>(), {
  currentAliasId: null,
  userMap: () => ({}),
})

const { t } = useI18n()
const { isReadOnly } = useGroupAccess(() => props.groupId)

// A suggestion links to recording the settlement; an archived group only shows it.
const NuxtLink = resolveComponent('NuxtLink')
const suggestionTag = computed(() => isReadOnly.value ? 'div' : NuxtLink)
const linkProps = (to: string) => isReadOnly.value ? {} : { to }

interface NormalizedSuggestion {
  key: string
  fromLabel: string
  toLabel: string
  amount: number
  isOutgoing: boolean
  isIncoming: boolean
  fromUserId?: string
  toUserId?: string
  fromAliasId?: string
  toAliasId?: string
  link: string
}

const isAliasSuggestion = (s: BalanceSuggestion | AliasSettlementSuggestion): s is AliasSettlementSuggestion => {
  return props.isAliasMode && 'fromAliasId' in s
}

const isCurrentUserDebtor = (s: BalanceSuggestion | AliasSettlementSuggestion): boolean => {
  if (isAliasSuggestion(s)) {
    return s.fromAliasId === props.currentAliasId
  }
  return s.fromUserId === props.currentUserId
}

const isCurrentUserCreditor = (s: BalanceSuggestion | AliasSettlementSuggestion): boolean => {
  if (isAliasSuggestion(s)) {
    return s.toAliasId === props.currentAliasId
  }
  return s.toUserId === props.currentUserId
}

const normalize = (s: BalanceSuggestion | AliasSettlementSuggestion, index: number): NormalizedSuggestion => {
  if (isAliasSuggestion(s)) {
    return {
      key: `${s.fromAliasId}-${s.toAliasId}-${index}`,
      fromLabel: s.fromAliasName,
      toLabel: s.toAliasName,
      amount: Number(s.amount) || 0,
      isOutgoing: isCurrentUserDebtor(s),
      isIncoming: isCurrentUserCreditor(s),
      fromAliasId: s.fromAliasId,
      toAliasId: s.toAliasId,
      link: `/groups/${props.groupId}/settle/confirm?fromAlias=${s.fromAliasId}&toAlias=${s.toAliasId}&amount=${s.amount}`,
    }
  }

  const normal = s as BalanceSuggestion
  return {
    key: `${normal.fromUserId}-${normal.toUserId}-${index}`,
    fromLabel: props.userMap[normal.fromUserId]?.firstName || t('settle.someone'),
    toLabel: props.userMap[normal.toUserId]?.firstName || t('settle.someone'),
    amount: Number(normal.amount) || 0,
    isOutgoing: isCurrentUserDebtor(normal),
    isIncoming: isCurrentUserCreditor(normal),
    fromUserId: normal.fromUserId,
    toUserId: normal.toUserId,
    link: `/groups/${props.groupId}/settle/confirm?from=${normal.fromUserId}&to=${normal.toUserId}&amount=${normal.amount}`,
  }
}

const normalized = computed(() => props.suggestions.map((s, index) => normalize(s, index)))

const yourSuggestions = computed(() =>
  normalized.value
    .filter(item => item.isOutgoing || item.isIncoming)
    .sort((a, b) => Number(b.isOutgoing) - Number(a.isOutgoing)),
)

const otherSuggestions = computed(() =>
  normalized.value.filter(item => !item.isOutgoing && !item.isIncoming),
)
</script>
