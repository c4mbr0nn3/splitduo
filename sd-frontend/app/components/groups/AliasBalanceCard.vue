<template>
  <div class="flex min-h-16 items-start gap-3 py-3">
    <!-- A subgroup is its people, so their overlapping avatars stand for it -->
    <div
      class="mt-0.5 flex shrink-0 -space-x-2"
      aria-hidden="true"
    >
      <UserAvatar
        v-for="member in visibleMembers"
        :key="member.id"
        :user="member as UserBasicInfo"
        :person-slot="personSlot(member.id)"
        size="md"
      />
    </div>
    <!-- The basis is in rem, so with enlarged text the balance drops below the name instead of squeezing it out -->
    <div class="flex min-w-0 flex-1 flex-wrap items-start justify-end gap-x-4 gap-y-1">
      <div class="min-w-0 flex-[1_1_9rem]">
        <h3 class="font-medium text-highlighted wrap-break-word">
          {{ balance.aliasName || $t('members.unnamedAlias') }}
        </h3>
        <p class="mt-0.5 flex flex-wrap gap-x-4 text-sm text-toned">
          <span>
            {{ $t('stats.paid') }}
            <span class="font-semibold text-highlighted">{{ formatCurrency(balance.expensePaid) }}</span>
          </span>
          <span>
            {{ $t('stats.share') }}
            <span class="font-semibold text-highlighted">{{ formatCurrency(balance.expenseShare) }}</span>
          </span>
        </p>
        <p
          v-if="hiddenMemberCount > 0 || balance.isSingleton"
          class="mt-1 flex flex-wrap items-center gap-2 text-sm text-muted"
        >
          <span v-if="hiddenMemberCount > 0">+{{ hiddenMemberCount }}</span>
          <UBadge
            v-if="balance.isSingleton"
            variant="soft"
            color="neutral"
            size="sm"
            :label="$t('members.singleton')"
          />
        </p>
      </div>

      <p class="shrink-0 text-right">
        <template v-if="balanceCents !== 0">
          <span
            class="block font-semibold"
            :class="balanceTone(balance.balance)"
          >{{ formatSignedCurrency(balance.balance) }}</span>
          <span class="block text-sm text-muted">
            {{ balanceCents > 0 ? $t('balance.isOwed') : $t('stats.owes') }}
          </span>
        </template>
        <span
          v-else
          class="block text-sm/6 text-muted"
        >{{ $t('balance.settled') }}</span>
      </p>
    </div>
  </div>
</template>

<script setup lang="ts">
import type { AliasBalance, UserBasicInfo } from '~/types/domain'
import { balanceTone } from '~/utils/balanceTone'
import { formatCurrency, formatSignedCurrency } from '~/utils/currency'

interface Props {
  groupId: string
  balance: AliasBalance
}
const props = defineProps<Props>()

const { personSlot } = useGroupPeople(() => props.groupId)

const MAX_AVATARS = 3
const visibleMembers = computed(() => props.balance.members?.slice(0, MAX_AVATARS) ?? [])
const hiddenMemberCount = computed(() => (props.balance.members?.length ?? 0) - visibleMembers.value.length)

// Rounded first, so half a cent left over by a split still reads as settled
const balanceCents = computed(() => Math.round(Number(props.balance.balance) * 100))
</script>
