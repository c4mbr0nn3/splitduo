<template>
  <div
    class="flex items-start pe-2 sm:pe-3 transition-colors"
    :class="isSettlement ? '' : 'hover:bg-muted'"
  >
    <component
      :is="isSettlement ? 'div' : NuxtLink"
      v-bind="isSettlement ? {} : { to: `/groups/${expense.groupId}/expenses/${expense.id}/edit` }"
      class="flex min-w-0 flex-1 items-start gap-3 rounded-2xl py-2.5 sm:py-3 ps-4 pe-2 sm:ps-6 focus-visible:-outline-offset-2"
    >
      <UserAvatar
        :user="payer"
        :person-slot="personSlot(expense.paidByUserId)"
        size="lg"
        class="mt-0.5 shrink-0"
        aria-hidden="true"
      />

      <div class="min-w-0 flex-1">
        <!-- The bases are in rem, so with enlarged text the amount drops below the title instead of squeezing it out -->
        <div class="flex flex-wrap items-baseline justify-end gap-x-3">
          <h3
            v-if="isSettlement && settlementHasReceiver"
            class="flex min-w-0 flex-[1_1_8rem] items-center gap-1.5 text-base leading-6 font-medium text-highlighted"
          >
            <span class="max-w-1/2 shrink-0 truncate">{{ settlementFromName }}</span>
            <UIcon
              name="i-lucide-arrow-right"
              class="size-4 shrink-0 text-muted"
              aria-hidden="true"
            />
            <span class="truncate">{{ settlementToName }}</span>
          </h3>
          <h3
            v-else
            class="flex-[1_1_8rem] truncate text-base leading-6 font-medium text-highlighted"
          >
            {{ expense.title }}
          </h3>
          <span class="shrink-0 font-semibold tabular-nums text-highlighted">
            {{ formatCurrency(expense.amount) }}
          </span>
        </div>

        <!-- Phones: payer and share, then the details on a line of their own.
             From sm up all three sit on one line. -->
        <div class="flex flex-wrap items-center gap-x-3 text-sm/4.5 text-toned sm:mt-0.5 sm:text-sm sm:flex-nowrap">
          <UBadge
            v-if="isSettlement"
            color="neutral"
            variant="soft"
            size="sm"
            icon="i-lucide-arrow-right-left"
          >
            {{ t('expenses.settlementBadge') }}
          </UBadge>
          <span
            v-else
            class="min-w-0 flex-[1_1_5.5rem] line-clamp-2 wrap-break-word text-xs/4.5 sm:line-clamp-1 sm:flex-none sm:text-sm"
          >{{ payerLabel }}</span>

          <span
            v-if="shareLabel"
            class="max-w-full shrink-0 text-xs tabular-nums sm:order-last"
          >{{ shareLabel }}</span>

          <!-- From sm up this is one line high: details that do not fit wrap out of
               sight whole, so none is cut in half. Most useful first. -->
          <div
            class="flex min-h-4 min-w-0 flex-wrap items-center gap-x-3 text-xs/4 text-muted sm:h-4 sm:flex-1 sm:overflow-hidden"
            :class="isSettlement ? 'flex-1' : 'basis-full sm:basis-0'"
          >
            <span>{{ formattedDate }}</span>
            <span
              v-if="categoryName"
              class="flex items-center gap-1"
            >
              <UIcon
                :name="categoryIcon"
                class="size-3.5 shrink-0"
                aria-hidden="true"
              />
              {{ categoryName }}
            </span>
            <span
              v-if="attachmentCount > 0"
              class="flex items-center gap-1"
              :title="t('expenses.attachments.hasAttachments')"
            >
              <UIcon
                name="i-lucide-paperclip"
                class="size-3.5 shrink-0"
                aria-hidden="true"
              />
              <span class="sr-only">{{ t('expenses.attachments.hasAttachments') }}</span>
              {{ attachmentCount }}
            </span>
            <span
              v-if="paymentModeName"
              class="hidden sm:inline"
            >{{ paymentModeName }}</span>
            <!-- Subgroup names rarely fit a phone, so there they shrink to a count -->
            <span
              v-if="!isSettlement && isAliasSplit"
              class="flex items-center gap-1 sm:hidden"
              :title="splitLabel"
            >
              <UIcon
                name="i-lucide-layers"
                class="size-3.5 shrink-0"
                aria-hidden="true"
              />
              <span aria-hidden="true">{{ splitCount }}</span>
              <span class="sr-only">{{ splitLabel }}</span>
            </span>
            <span
              v-if="!isSettlement"
              class="hidden min-w-16 flex-1 truncate sm:block"
              :title="splitLabel"
            >{{ splitLabel }}</span>
          </div>
        </div>
      </div>
    </component>

    <UiButtonDropdown
      v-if="canWrite"
      class="mt-1.5 sm:mt-2 shrink-0"
      icon-only
      dropdown-icon="i-lucide-ellipsis-vertical"
      :menu-label="`${t('common.actions')}: ${expense.title}`"
      size="sm"
      variant="ghost"
      color="neutral"
      :items="dropdownItems"
      :disabled="isDeletingExpense"
    />
  </div>
</template>

<script setup lang="ts">
import type { DeepReadonly } from 'vue'
// Imported because Nuxt resolves component names at build time, and it does not
// rewrite a resolveComponent() call made inside a template expression.
import { NuxtLink } from '#components'
import type { Alias, Expense, User } from '~/types/domain'

const { t } = useI18n()

interface Props {
  expense: Expense
  currentUser?: User | null
  currentUserAliasId?: string | null
  aliases?: DeepReadonly<Alias[]>
  /** Short name that is unambiguous in this group; the full name is used without it */
  payerName?: string
}
const props = withDefaults(defineProps<Props>(), {
  currentUser: null,
  payerName: undefined,
})

const { getCategoryName } = useCategories()
const { getPaymentModeName } = usePaymentModes()
const modal = useModal()
const { canWrite } = useGroupAccess(() => props.expense.groupId)
const { personSlot } = useGroupPeople(() => props.expense.groupId)
const { deleteExpense: deleteExpenseApi } = useExpenses(props.expense.groupId)

const isDeletingExpense = ref(false)

// Computed properties for category and payment mode names
const categoryName = computed(() => {
  if (isSettlement.value || props.expense.categoryId == null) return ''
  return getCategoryName(Number(props.expense.categoryId))
})

// "Other" says nothing about how it was paid, and repeats next to the category "Other"
const OTHER_PAYMENT_MODE_ID = 1
const paymentModeName = computed(() => {
  const paymentModeId = Number(props.expense.paymentModeId)
  return paymentModeId === OTHER_PAYMENT_MODE_ID ? '' : getPaymentModeName(paymentModeId)
})

const isSettlement = computed(() => Number(props.expense.expenseTypeId) === 1)

const settlementFromName = computed(() => props.expense.paidByUser.firstName || '')

const settlementToName = computed(() => {
  if (props.expense.aliasSplits?.length) {
    return props.expense.aliasSplits[0]?.aliasName || ''
  }
  return props.expense.splits?.[0]?.user?.firstName || ''
})

const settlementHasReceiver = computed(() => Boolean(settlementToName.value))

const formattedDate = computed(() => {
  return formatDateString(props.expense.expenseDate)
})

// By category id, because names are translated
const CATEGORY_ICONS: Record<number, string> = {
  2: 'i-lucide-shopping-basket', // groceries
  3: 'i-lucide-car', // transportation
  4: 'i-lucide-plug', // utilities
  5: 'i-lucide-ticket', // entertainment
  6: 'i-lucide-heart-pulse', // health
  7: 'i-lucide-graduation-cap', // education
  8: 'i-lucide-plane', // travel
  9: 'i-lucide-shopping-bag', // shopping
  10: 'i-lucide-house', // housing
  11: 'i-lucide-utensils', // dining
}

const categoryIcon = computed(() => CATEGORY_ICONS[Number(props.expense.categoryId)] ?? 'i-lucide-tag')

const payer = computed(() => ({ ...props.expense.paidByUser, id: props.expense.paidByUserId }))

const payerLabel = computed(() => {
  if (props.expense.paidByUserId === props.currentUser?.id) return t('expenses.paidByYou')
  const { firstName, lastName } = props.expense.paidByUser
  return t('expenses.paidByName', { name: props.payerName ?? `${firstName} ${lastName ?? ''}`.trim() })
})

const isAliasSplit = computed(() => {
  return Array.isArray(props.expense.aliasSplits) && props.expense.aliasSplits.length > 0
})

// What this expense costs the reader; empty when they have no part in it
const shareLabel = computed(() => {
  if (isSettlement.value) return ''
  const share = isAliasSplit.value
    ? props.expense.aliasSplits?.find(split => split.aliasId === props.currentUserAliasId)?.splitAmount
    : props.expense.splits.find(split => split.userId === props.currentUser?.id)?.splitAmount
  if (!Number(share)) return ''
  return t(isAliasSplit.value ? 'expenses.aliasShare' : 'expenses.yourShare', { amount: formatCurrency(share ?? 0) })
})

const splitCount = computed(() => {
  if (isAliasSplit.value) return (props.expense.aliasSplits || []).length
  return props.expense.splits?.length || 0
})

const attachmentCount = computed(() => Number(props.expense.attachmentCount || 0))

const splitLabel = computed(() => {
  if (!isAliasSplit.value) return t('expenses.peopleCount', { count: splitCount.value })
  const names = (props.expense.aliasSplits || []).map(s => s.aliasName).join(', ')
  return t('expenses.splitAmong', { names })
})

const emit = defineEmits<{
  'expense-deleted': [expenseId: string]
}>()

const confirmDeleteExpense = async () => {
  const confirmed = await modal.error({
    title: t('expenses.deleteTitle'),
    subtitle: t('expenses.deleteConfirm'),
    content: t('expenses.deleteContent'),
    confirmText: t('expenses.deleteButton'),
    cancelText: t('common.cancel'),
  })

  if (confirmed) {
    await deleteExpense()
  }
}

const deleteExpense = async () => {
  isDeletingExpense.value = true
  try {
    await deleteExpenseApi(props.expense.id)
    emit('expense-deleted', props.expense.id)
  }
  catch (error) {
    console.error('Failed to delete expense:', error)
  }
  finally {
    isDeletingExpense.value = false
  }
}

const navigateToEdit = () => {
  if (!props.expense.id) return
  navigateTo(`/groups/${props.expense.groupId}/expenses/${props.expense.id}/edit`)
}

const dropdownItems = computed(() => {
  const items: Array<{ label?: string, icon?: string, color?: string, onSelect?: () => void, type?: string }> = []
  if (!isSettlement.value) {
    items.push({
      label: t('expenses.edit'),
      icon: 'i-lucide-edit-2',
      onSelect: navigateToEdit,
    })
    items.push({
      type: 'separator',
    })
  }
  items.push({
    label: t('expenses.delete'),
    icon: 'i-lucide-trash-2',
    color: 'error',
    onSelect: confirmDeleteExpense,
  })
  return items
})
</script>
