<template>
  <section v-if="paidByMembers > 0 || paidByFormerMembers > 0">
    <h2 class="font-display text-xl font-semibold text-highlighted">
      {{ isAliasMode ? $t('stats.whoPaid') : $t('stats.paidByMember') }}
    </h2>
    <!-- Hidden from screen readers: the balance rows that follow state every amount in text -->
    <UiShareBar
      class="mt-3"
      size="lg"
      :segments="segments"
    />
    <p
      v-if="paidByFormerMembers > 0"
      class="mt-3 flex flex-wrap items-center gap-x-2 text-sm"
    >
      <span
        class="size-4 shrink-0 rounded-full bg-accented"
        aria-hidden="true"
      />
      {{ $t('expenses.leftGroup') }}
      <span class="font-semibold text-highlighted">{{ formatCurrency(paidByFormerMembers) }}</span>
    </p>
  </section>
</template>

<script setup lang="ts">
import type { ShareSegment } from '~/components/ui/ShareBar.vue'
import type { AliasBalance, Balance, NormalBalance } from '~/types/domain'
import { formatCurrency } from '~/utils/currency'

interface Props {
  groupId: string
  balances: Balance[]
  groupTotal: number
  isAliasMode?: boolean
}
const props = withDefaults(defineProps<Props>(), {
  isAliasMode: false,
})

const { t } = useI18n()
const { user: currentUser } = useAuth()
const { personSlot } = useGroupPeople(() => props.groupId)

// First names are enough to tell people apart, unless two members share one
const memberName = (userId: string, user: NormalBalance['user']) => {
  if (userId === currentUser.value?.id) return t('expenses.you')
  const isShared = (props.balances as NormalBalance[]).filter(other => other.user.firstName === user.firstName).length > 1
  return isShared ? `${user.firstName} ${user.lastName ?? ''}`.trim() : user.firstName ?? ''
}

const toMemberSegment = ({ userId, user, expensePaid }: NormalBalance): ShareSegment => {
  return { key: userId, name: memberName(userId, user), amount: Number(expensePaid), slots: [personSlot(userId)] }
}

const toAliasSegment = ({ aliasId, aliasName, expensePaid, members }: AliasBalance): ShareSegment => ({
  key: aliasId,
  name: aliasName || t('members.unnamedAlias'),
  amount: Number(expensePaid),
  slots: members.map(member => personSlot(member.id)),
})

const memberSegments = computed(() => props.isAliasMode
  ? (props.balances as AliasBalance[]).map(toAliasSegment)
  : (props.balances as NormalBalance[]).map(toMemberSegment))

const paidByMembers = computed(() => memberSegments.value.reduce((sum, segment) => sum + segment.amount, 0))

// Balances cover current members only, while the group total also counts what
// people who have left paid. Without that part the bar would not be the total.
const paidByFormerMembers = computed(() => {
  const unaccounted = props.groupTotal - paidByMembers.value
  return unaccounted >= 0.01 ? unaccounted : 0
})

const segments = computed<ShareSegment[]>(() => paidByFormerMembers.value > 0
  ? [...memberSegments.value, { key: 'former-members', name: t('expenses.leftGroup'), amount: paidByFormerMembers.value, slots: [] }]
  : memberSegments.value)
</script>
