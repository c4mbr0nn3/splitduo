<template>
  <section>
    <h2 class="font-display text-2xl font-semibold tracking-tight text-highlighted">
      {{ readOnly ? $t('recurring.waitingApproval') : $t('recurring.approvalQueue') }}
      <span class="font-normal text-muted">{{ pendingInstances.length }}</span>
    </h2>
    <p
      v-if="!readOnly"
      class="mt-1 text-sm text-toned text-balance"
    >
      {{ $t('recurring.approvalQueueHint') }}
    </p>
    <!-- Rows run edge to edge, so the panel has no padding of its own -->
    <UCard
      class="mt-3"
      :ui="{ body: 'p-0 sm:p-0' }"
    >
      <ul class="divide-y divide-default">
        <li
          v-for="instance in pendingInstances"
          :key="instance.id"
          class="flex flex-wrap items-center gap-x-4 gap-y-3 px-4 py-4 sm:px-6"
        >
          <!-- The bases are in rem, so with enlarged text the parts move below each other instead of being squeezed -->
          <div class="flex min-w-0 flex-[1_1_16rem] flex-wrap items-start gap-x-3 gap-y-1">
            <UserAvatar
              v-if="payers[instance.templateId]"
              :user="payers[instance.templateId]!.user"
              :person-slot="payers[instance.templateId]!.slot"
              size="lg"
              class="mt-0.5 shrink-0"
              aria-hidden="true"
            />
            <div class="min-w-0 flex-[1_1_9rem]">
              <!-- The basis is in rem, so with enlarged text the amount drops below the title instead of breaking its words -->
              <div class="flex flex-wrap items-baseline gap-x-3">
                <h3 class="min-w-0 flex-[1_1_8rem] text-base leading-6 font-medium text-highlighted wrap-break-word">
                  {{ instance.templateTitle }}
                </h3>
                <span class="shrink-0 text-lg/6 font-semibold tabular-nums text-highlighted">
                  {{ formatCurrency(instance.amount) }}
                </span>
              </div>
              <p class="flex flex-wrap gap-x-3 text-sm text-toned">
                <span>{{ formatDateString(instance.periodDate) }}</span>
                <span v-if="payers[instance.templateId]">{{ payers[instance.templateId]!.label }}</span>
                <span v-if="shareLabel(instance)">{{ shareLabel(instance) }}</span>
              </p>
            </div>
          </div>
          <div
            v-if="!readOnly"
            class="flex w-full flex-wrap gap-2 sm:w-auto"
          >
            <UButton
              icon="i-lucide-check"
              class="flex-1 justify-center sm:flex-none"
              :aria-label="`${$t('recurring.approve')}: ${describe(instance)}`"
              :loading="isApproving === instance.id"
              @click="emit('approve', instance.id)"
            >
              {{ $t('recurring.approve') }}
            </UButton>
            <UButton
              color="neutral"
              variant="ghost"
              class="justify-center"
              :aria-label="`${$t('recurring.reject')}: ${describe(instance)}`"
              :loading="isRejecting === instance.id"
              @click="confirmReject(instance)"
            >
              {{ $t('recurring.reject') }}
            </UButton>
          </div>
        </li>
      </ul>
    </UCard>
  </section>
</template>

<script setup lang="ts">
import type { DeepReadonly } from 'vue'
import type { RecurringExpenseInstance, UserBasicInfo } from '~/types/domain'

/** The person whose money a recurring expense takes. */
export interface RecurringPayer {
  user: UserBasicInfo
  slot: number | null
  label: string
}

const props = withDefaults(defineProps<{
  pendingInstances: DeepReadonly<RecurringExpenseInstance[]>
  isApproving?: string | null
  isRejecting?: string | null
  readOnly?: boolean
  /** By template id. A payer who is unknown or has left the group is missing. */
  payers?: Record<string, RecurringPayer>
  currentUserId?: string
}>(), {
  isApproving: null,
  isRejecting: null,
  payers: () => ({}),
  currentUserId: '',
})

const emit = defineEmits<{
  approve: [instanceId: string]
  reject: [instanceId: string]
}>()

const { t } = useI18n()
const modal = useModal()

// One template can wait several times over, so the date is part of the name
const describe = (instance: DeepReadonly<RecurringExpenseInstance>): string =>
  `${instance.templateTitle}, ${formatDateString(instance.periodDate)}`

// Empty when the reader has no part in it. Subgroup splits name no person.
const shareLabel = (instance: DeepReadonly<RecurringExpenseInstance>): string => {
  const share = Number(instance.splits?.find(split => split.userId === props.currentUserId)?.splitAmount)
  return share ? t('expenses.yourShare', { amount: formatCurrency(share) }) : ''
}

const confirmReject = async (instance: DeepReadonly<RecurringExpenseInstance>): Promise<void> => {
  const confirmed = await modal.error({
    title: t('recurring.rejectTitle'),
    subtitle: t('recurring.rejectConfirm'),
    content: t('recurring.rejectContent', { title: instance.templateTitle }),
    confirmText: t('recurring.reject'),
    cancelText: t('common.cancel'),
  })

  if (confirmed) {
    emit('reject', instance.id)
  }
}
</script>
