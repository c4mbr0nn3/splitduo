<template>
  <div class="flex min-h-16 items-start gap-3 py-3">
    <UserAvatar
      :user="balance.user as UserBasicInfo"
      :person-slot="personSlot(balance.userId)"
      size="lg"
      class="mt-0.5 shrink-0"
      aria-hidden="true"
    />
    <!-- The basis is in rem, so with enlarged text the balance drops below the name instead of squeezing it out -->
    <div class="flex min-w-0 flex-1 flex-wrap items-start justify-end gap-x-4 gap-y-1">
      <div class="min-w-0 flex-[1_1_9rem]">
        <div class="flex flex-wrap items-center gap-x-2 gap-y-0.5">
          <h3 class="min-w-0 font-medium text-highlighted wrap-break-word">
            {{ `${balance.user.firstName} ${balance.user.lastName ?? ''}`.trim() }}
          </h3>
          <UBadge
            v-if="isCurrentUser"
            size="sm"
            variant="soft"
            color="neutral"
            :label="$t('members.you')"
          />
        </div>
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
      </div>

      <p class="shrink-0 text-right">
        <template v-if="balanceCents !== 0">
          <span
            class="block font-semibold"
            :class="balanceTone(balance.balance)"
          >{{ formatSignedCurrency(balance.balance) }}</span>
          <span class="block text-sm text-muted">
            {{ direction }}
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
import type { NormalBalance, UserBasicInfo } from '~/types/domain'
import { balanceTone } from '~/utils/balanceTone'
import { formatCurrency, formatSignedCurrency } from '~/utils/currency'

interface Props {
  groupId: string
  balance: NormalBalance
}
const props = defineProps<Props>()

const { t } = useI18n()
const { user: currentUser } = useAuth()
const { personSlot } = useGroupPeople(() => props.groupId)

// Rounded first, so half a cent left over by a split still reads as settled
const balanceCents = computed(() => Math.round(Number(props.balance.balance) * 100))

const isCurrentUser = computed(() => props.balance.userId === currentUser.value?.id)

const direction = computed(() => {
  if (isCurrentUser.value) return balanceCents.value > 0 ? t('balance.youreOwed') : t('balance.youOwe')
  return balanceCents.value > 0 ? t('balance.isOwed') : t('stats.owes')
})
</script>
