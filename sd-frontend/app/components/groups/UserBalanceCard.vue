<template>
  <UCard v-if="balance">
    <div
      class="grid grid-cols-1 gap-5"
      :class="hasSpending ? 'md:grid-cols-2 md:gap-10' : ''"
    >
      <div
        class="flex flex-wrap items-end justify-between gap-x-3 gap-y-4"
        :class="hasSpending ? 'md:flex-col md:items-start md:justify-start' : ''"
      >
        <div class="min-w-0">
          <h2 class="text-base font-medium text-toned wrap-break-word">
            {{ statement }}
          </h2>
          <p
            class="mt-1 font-display text-[length:min(2.25rem,11vw)] leading-tight whitespace-nowrap sm:text-5xl font-semibold tracking-tight proportional-nums"
            :class="balanceTone(balance.balance)"
          >
            {{ signedBalance }}
          </p>
        </div>
        <UButton
          :to="`/groups/${groupId}/settle`"
          color="neutral"
          variant="soft"
          trailing-icon="i-lucide-arrow-right"
          :class="hasSpending ? 'md:order-last' : ''"
        >
          {{ canSettle ? $t('stats.settleUp') : $t('settle.viewAll') }}
        </UButton>
        <p
          v-if="hasSpending"
          class="flex w-full flex-wrap gap-x-4 gap-y-1 text-sm text-toned"
        >
          <span>
            {{ isAliasMode ? $t('stats.aliasPaid') : $t('expenses.paidByYou') }}
            <span class="font-semibold text-highlighted">{{ formatCurrency(balance.expensePaid) }}</span>
          </span>
          <i18n-t
            :keypath="isAliasMode ? 'expenses.aliasShare' : 'expenses.yourShare'"
            tag="span"
            scope="global"
            class="inline-block first-letter:uppercase"
          >
            <template #amount>
              <span class="font-semibold text-highlighted">{{ formatCurrency(balance.expenseShare) }}</span>
            </template>
          </i18n-t>
        </p>
      </div>

      <div
        v-if="hasSpending"
        class="border-t border-default pt-5 md:border-0 md:pt-0"
      >
        <div class="flex items-baseline justify-between gap-3">
          <h2 class="text-base font-medium text-toned">
            {{ $t('stats.whoPaid') }}
          </h2>
          <p class="text-sm text-toned">
            {{ $t('stats.groupTotal') }}
            <span class="font-semibold text-highlighted">{{ formatCurrency(groupTotal) }}</span>
          </p>
        </div>
        <UiShareBar
          class="mt-3"
          size="lg"
          :segments="payers"
        />
        <ul class="mt-3 flex flex-wrap gap-x-5 gap-y-2 text-sm">
          <li
            v-for="payer in contributors"
            :key="payer.key"
            class="flex max-w-full flex-wrap items-center gap-x-2"
          >
            <span
              class="flex shrink-0 -space-x-0.5"
              aria-hidden="true"
            >
              <UserAvatar
                v-for="(person, index) in payer.people"
                :key="person.id"
                :user="person"
                :person-slot="payer.slots[index]"
                size="xs"
              />
              <span
                v-if="!payer.people.length"
                class="size-6 rounded-full bg-accented"
              />
            </span>
            <span class="truncate">{{ payer.name }}</span>
            <span class="font-semibold text-highlighted">{{ formatCurrency(payer.amount) }}</span>
          </li>
        </ul>
      </div>
    </div>
  </UCard>
</template>

<script setup lang="ts">
import type { ShareSegment } from '~/components/ui/ShareBar.vue'
import type { UserBasicInfo } from '~/types/domain'
import { balanceTone } from '~/utils/balanceTone'
import { formatCurrency, formatSignedCurrency } from '~/utils/currency'

interface BalanceDisplay {
  balance: number
  expensePaid: number
  expenseShare: number
  aliasName?: string
}

/** What one member or subgroup paid. `people` lines up with the segment's `slots`. */
export interface Payer extends ShareSegment {
  people: UserBasicInfo[]
}

interface Props {
  groupId: string
  balance?: BalanceDisplay | null
  payers?: Payer[]
  groupTotal?: number
  isAliasMode?: boolean
}
const props = withDefaults(defineProps<Props>(), {
  balance: null,
  payers: () => [],
  groupTotal: 0,
  isAliasMode: false,
})

const { t } = useI18n()
const { canWrite } = useGroupAccess(() => props.groupId)

// The page behind the button also holds the settlement history, so with nothing
// to settle (or an archived group) it stays reachable under an honest name.
const canSettle = computed(() => canWrite.value && balanceCents.value !== 0)

// People who paid nothing have no share of the bar, so a line for them is noise
const contributors = computed(() => props.payers.filter(payer => payer.amount > 0))

// Before the first expense every other figure is zero and says nothing
const hasSpending = computed(() => props.groupTotal > 0)

// Rounded first, so half a cent left over by a split still reads as settled
const balanceCents = computed(() => Math.round((props.balance?.balance ?? 0) * 100))

const statement = computed(() => {
  const name = props.balance?.aliasName || t('members.unnamedAlias')
  if (balanceCents.value > 0) return props.isAliasMode ? t('balance.aliasOwed', { name }) : t('balance.youreOwed')
  if (balanceCents.value < 0) return props.isAliasMode ? t('balance.aliasOwes', { name }) : t('balance.youOwe')
  return props.isAliasMode ? `${name}: ${t('balance.settled')}` : t('balance.settled')
})

const signedBalance = computed(() => formatSignedCurrency(props.balance?.balance ?? 0))
</script>
