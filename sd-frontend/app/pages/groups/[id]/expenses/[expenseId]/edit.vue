<template>
  <div class="flex flex-col items-center py-6 sm:py-8">
    <!-- The form brings its own header. Without the form, the page still needs a title and a way back -->
    <UiCardHeader
      v-if="pageLoading || loadError"
      :title="pageTitle"
      size="lg"
      :back-to="`/groups/${groupId}`"
      class="mb-6 w-full max-w-2xl flex-none"
    />

    <ExpensesExpenseFormSkeleton v-if="pageLoading" />

    <UiEmptyState
      v-else-if="loadError"
      icon="i-lucide-circle-alert"
      :title="$t('toasts.expenses.loadOneFailed')"
    >
      <template #action>
        <UButton
          color="neutral"
          variant="soft"
          @click="retryLoad"
        >
          {{ $t('groups.retry') }}
        </UButton>
      </template>
    </UiEmptyState>

    <div
      v-else
      class="w-full max-w-2xl space-y-4"
    >
      <!-- Archived groups keep this page as the expense's details view -->
      <UAlert
        v-if="isReadOnly"
        color="neutral"
        variant="soft"
        icon="i-lucide-archive"
        :title="$t('groups.readOnlyBanner')"
      />
      <ExpensesExpenseForm
        v-model="expenseFormData"
        :title="pageTitle"
        :read-only="isReadOnly"
        :submit-label="$t('expenses.updateExpense')"
        :pre-selected-group-id="groupId"
        :expense-id="expenseId"
        :loading="isUpdating"
        :orphaned-splits="orphanedSplits"
        @submit="onSubmit"
        @cancel="goBack"
        @add-attachment="onAddAttachment"
      />
      <UCard v-if="expenseId">
        <h2 class="mb-4 font-display text-xl font-semibold text-highlighted">
          {{ $t('expenses.attachments.title') }}
        </h2>
        <ExpensesExpenseAttachmentsList
          v-if="attachments"
          :group-id="groupId"
          :expense-id="expenseId"
          :instance="attachments"
          :read-only="isReadOnly"
        />
      </UCard>
    </div>
  </div>
</template>

<script setup lang="ts">
import type { Expense, GroupMember, SplitMode } from '~/types/domain'

interface ExpenseFormModel {
  expenseId?: string
  groupId?: string
  title?: string
  description?: string
  amount?: string
  paidByUserId?: string
  expenseDate?: string
  categoryId?: number
  paymentModeId?: number
  splits?: { userId: string, included: boolean, splitAmount: number | null, splitPercentage?: number | null }[]
  aliasSplits?: { aliasId: string, included: boolean, splitAmount: number | null, splitPercentage?: number | null }[]
  splitMode?: SplitMode
}

interface SplitItem {
  userId: string
  included: boolean
  splitAmount: number | null
  splitPercentage?: number | null
}

interface AliasSplitItem {
  aliasId: string
  aliasName?: string
  included: boolean
  splitAmount: number | null
  splitPercentage?: number | null
}

const { t } = useI18n()
const route = useRoute()
const groupId = String(route.params.id)
const expenseId = route.params.expenseId ? String(route.params.expenseId) : undefined

const { currentExpense, fetchExpense, updateExpense } = useExpenses(groupId)
const { fetchGroup, fetchGroupMembers } = useGroups()
const { isReadOnly } = useGroupAccess(groupId)
const pageTitle = computed(() => isReadOnly.value ? t('expenses.viewExpense') : t('expenses.editExpense'))

// Create the attachments composable at setup scope so Nuxt context (useApi,
// useI18n, useNotifications) is available — calling it inside an async event
// handler loses the context and the upload fails silently. The single shared
// instance is passed down to ExpensesExpenseAttachmentsList so uploads and the
// displayed list share the same reactive source.
const attachments = expenseId ? useExpenseAttachments(groupId, expenseId) : null

const isUpdating = ref(false)

const onAddAttachment = async (file: File): Promise<void> => {
  if (!attachments) return
  try {
    await attachments.uploadAttachment(file)
  }
  catch {
    // Error shown via toast
  }
}

// Form data state
const expenseFormData = ref<ExpenseFormModel>({
  groupId: undefined,
  title: '',
  description: '',
  amount: undefined,
  paidByUserId: undefined,
  expenseDate: new Date().toISOString().split('T')[0],
  categoryId: undefined,
  paymentModeId: undefined,
  splits: [],
})

// Watch currentExpense and update form data
watch(currentExpense, (expense) => {
  if (expense) {
    const e = expense as unknown as Expense
    const isAliasMode = Array.isArray(e.aliasSplits) && e.aliasSplits.length > 0
    const mappedSplits = isAliasMode ? [] : (mapSplits(e.splits) || [])
    const mappedAliasSplits = isAliasMode ? (mapAliasSplits(e.aliasSplits) || []) : []

    expenseFormData.value = {
      expenseId: e.id,
      groupId: e.groupId,
      title: e.title,
      description: e.description ?? '',
      amount: String(e.amount ?? ''),
      paidByUserId: e.paidByUserId,
      expenseDate: e.expenseDate ? new Date(e.expenseDate).toISOString().split('T')[0] : new Date().toISOString().split('T')[0],
      categoryId: Number(e.categoryId) || undefined,
      paymentModeId: Number(e.paymentModeId) || undefined,
      splits: mappedSplits,
      aliasSplits: mappedAliasSplits,
      splitMode: 'amounts',
    }
  }
}, { immediate: true })

const mapSplits = (splits: { userId?: string, splitAmount?: number | string }[] | undefined): SplitItem[] => {
  if (!Array.isArray(splits)) return []
  return splits.map((s) => {
    return {
      userId: s.userId ?? '',
      included: true,
      splitAmount: s.splitAmount != null ? Number(s.splitAmount) : null,
      splitPercentage: null,
    }
  })
}

const mapAliasSplits = (aliasSplits: { aliasId?: string, aliasName?: string, splitAmount?: number | string }[] | null | undefined): AliasSplitItem[] => {
  if (!Array.isArray(aliasSplits)) return []
  return aliasSplits.map((s) => {
    return {
      aliasId: s.aliasId ?? '',
      aliasName: s.aliasName,
      included: true,
      splitAmount: s.splitAmount != null ? Number(s.splitAmount) : null,
      splitPercentage: null,
    }
  })
}

// Splits saved for members who have since left the group. Stays [] until both
// the expense and the member list are loaded (avoids flagging every split as
// orphaned during the fetch race).
const groupMembers = ref<GroupMember[]>([])
const orphanedSplits = computed<SplitItem[]>(() => {
  const e = currentExpense.value as unknown as Expense | null
  if (!e || groupMembers.value.length === 0) return []
  return (mapSplits(e.splits) || [])
    .filter(s => s.userId && !groupMembers.value.some(m => m.userId === s.userId))
})

const onSubmit = async (payload: { groupId: string, expenseData: Record<string, unknown> }): Promise<void> => {
  const { expenseData } = payload
  isUpdating.value = true
  try {
    const updatedExpense = await updateExpense(expenseId!, expenseData)
    if (updatedExpense) {
      await navigateTo(`/groups/${groupId}`)
    }
  }
  catch (error: unknown) {
    console.error('Failed to update expense:', error)
  }
  finally {
    isUpdating.value = false
  }
}

const { goBack } = useSmartBack(`/groups/${groupId}`)

// Page-level gate: wait for the expense fetch before rendering the form
const pageLoading = ref(true)
const loadError = ref(false)

const loadExpense = async () => {
  pageLoading.value = true
  loadError.value = false
  try {
    if (groupId && expenseId) {
      const [members] = await Promise.all([
        fetchGroupMembers(groupId),
        fetchExpense(expenseId),
        fetchGroup(groupId),
      ])
      groupMembers.value = members ?? []
    }
  }
  catch {
    loadError.value = true
  }
  finally {
    pageLoading.value = false
  }
}

const retryLoad = async () => {
  await loadExpense()
  await restoreLostFocus()
}

onMounted(async () => {
  await loadExpense()
})

useHead({
  title: computed(() => `${pageTitle.value} - ${currentExpense.value?.title || ''}`),
})

definePageMeta({
  middleware: 'auth',
})
</script>
