<template>
  <div class="flex flex-col items-center py-6 sm:py-8">
    <!-- The form brings its own header. Without the form, the page still needs a title and a way back -->
    <UiCardHeader
      v-if="pageLoading || loadError || isReadOnly"
      :title="$t('expenses.addNew')"
      size="lg"
      :back-to="preSelectedGroupId ? `/groups/${preSelectedGroupId}` : '/groups'"
      class="mb-6 w-full max-w-2xl flex-none"
    />

    <ExpensesExpenseFormSkeleton v-if="pageLoading" />

    <UiEmptyState
      v-else-if="loadError"
      icon="i-lucide-circle-alert"
      :title="$t('groups.unableToLoad')"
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

    <GroupsReadOnlyGate
      v-else
      :group-id="preSelectedGroupId"
    >
      <ExpensesExpenseForm
        v-model="expenseFormData"
        :title="$t('expenses.addNew')"
        :submit-label="$t('expenses.addExpense')"
        :pre-selected-group-id="preSelectedGroupId"
        :loading="isCreating"
        show-add-more
        @submit="onSubmit"
        @add-more="onAddMore"
        @cancel="goBack"
        @add-attachment="onAddAttachment"
        @remove-attachment="onRemoveAttachment"
      />
    </GroupsReadOnlyGate>
  </div>
</template>

<script setup lang="ts">
import type { CreateExpenseRequest, SplitMode } from '~/types/domain'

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

const { t } = useI18n()
const { showError } = useNotifications()
const route = useRoute()
const { receiptImageUrl, clearReceiptImage } = useReceiptScan()

onUnmounted(() => clearReceiptImage())

// Check if groupId is passed as query parameter (from group page) or route parameter
const preSelectedGroupId = computed<string | null>(() => {
  const id = route.query.groupId || route.params.groupId
  return id ? String(id) : null
})

const { isReadOnly } = useGroupAccess(preSelectedGroupId)

// Page-level gate: wait for group data before rendering the form
const { fetchGroups, fetchGroup } = useGroups()
const pageLoading = ref(true)
const loadError = ref(false)

const retryLoad = async () => {
  loadError.value = false
  pageLoading.value = true
  try {
    await fetchGroups()
    if (preSelectedGroupId.value) {
      await fetchGroup(preSelectedGroupId.value)
    }
  }
  catch {
    loadError.value = true
  }
  finally {
    pageLoading.value = false
  }
  await restoreLostFocus()
}

onMounted(async () => {
  try {
    await fetchGroups()
    if (preSelectedGroupId.value) {
      await fetchGroup(preSelectedGroupId.value)
    }
  }
  catch {
    loadError.value = true
  }
  finally {
    pageLoading.value = false
  }
})

const getInitialFormData = (): ExpenseFormModel => ({
  groupId: preSelectedGroupId.value ?? undefined,
  title: typeof route.query.title === 'string' ? route.query.title : '',
  description: typeof route.query.description === 'string' ? route.query.description : '',
  amount: route.query.amount ? String(route.query.amount) : undefined,
  paidByUserId: undefined,
  expenseDate: typeof route.query.expenseDate === 'string' ? route.query.expenseDate : new Date().toISOString().split('T')[0],
  categoryId: route.query.categoryId ? Number(route.query.categoryId) : undefined,
  paymentModeId: route.query.paymentModeId ? Number(route.query.paymentModeId) : undefined,
  splits: [],
  splitMode: 'amounts' as SplitMode,
})

// Form data state
const expenseFormData = ref(getInitialFormData())
const stashedFiles = ref<File[]>([])

// Loading states
const isCreating = ref(false)

// useExpenses must be called at setup scope (it uses useI18n/useNotifications).
// groupId isn't known until submit, so bridge via a reactive ref.
const activeGroupId = ref('')
const { createExpense } = useExpenses(activeGroupId)

// useExpenseAttachments must also be called at setup scope (it uses useApi/
// useI18n/useNotifications). groupId/expenseId aren't known until after
// createExpense resolves, so bridge via reactive refs — uploadAttachment
// reads them at call time, not construction time.
const activeExpenseId = ref('')
const attachmentsComposable = useExpenseAttachments(activeGroupId, activeExpenseId)

// Upload all attachments (scanned receipt + manually stashed files) in
// parallel. Uses Promise.allSettled so a single failure doesn't reject the
// whole batch — each file is independent and non-fatal (the expense is
// already created).
const uploadAllAttachments = async (): Promise<void> => {
  const files: File[] = []

  // Collect scanned receipt (if any) as a File
  if (receiptImageUrl.value) {
    try {
      const blob = await fetch(receiptImageUrl.value).then(r => r.blob())
      files.push(new File([blob], 'receipt.jpg', { type: blob.type }))
    }
    catch {
      showError(t('toasts.attachments.autoUploadFailed'))
    }
  }

  // Add manually stashed files
  files.push(...stashedFiles.value)

  if (files.length === 0) return

  const results = await Promise.allSettled(
    files.map(f => attachmentsComposable.uploadAttachment(f)),
  )

  const failures = results.filter(r => r.status === 'rejected')
  if (failures.length > 0) {
    showError(t('toasts.attachments.autoUploadFailed'))
  }

  stashedFiles.value = []
}

// Form submission
const onSubmit = async (payload: { groupId: string, expenseData: Record<string, unknown> }) => {
  const { groupId, expenseData } = payload
  activeGroupId.value = groupId
  isCreating.value = true
  try {
    const createdExpense = await createExpense(expenseData as CreateExpenseRequest)

    if (createdExpense) {
      // Auto-attach the scanned receipt and any manually selected files to the
      // newly created expense. Non-fatal: the expense is already created, so
      // a failure only shows a toast.
      activeExpenseId.value = createdExpense.id
      await uploadAllAttachments()
      clearReceiptImage()
      await navigateTo(`/groups/${groupId}`)
    }
  }
  catch (error: unknown) {
    console.error('Failed to create expense:', error)
  }
  finally {
    isCreating.value = false
  }
}

const onAddMore = async (payload: { groupId: string, expenseData: Record<string, unknown> }) => {
  const { groupId, expenseData } = payload
  activeGroupId.value = groupId
  isCreating.value = true
  try {
    const createdExpense = await createExpense(expenseData as CreateExpenseRequest)

    if (createdExpense) {
      activeExpenseId.value = createdExpense.id
      await uploadAllAttachments()
      clearReceiptImage()
      const resetData = getInitialFormData()
      resetData.groupId = groupId
      resetData.splitMode = expenseFormData.value.splitMode
      expenseFormData.value = resetData
    }
  }
  catch (error: unknown) {
    console.error('Failed to create expense:', error)
  }
  finally {
    isCreating.value = false
  }
}

const onAddAttachment = (file: File): void => {
  stashedFiles.value.push(file)
}

const onRemoveAttachment = (file: File): void => {
  const index = stashedFiles.value.findIndex(f => f.name === file.name && f.size === file.size)
  if (index >= 0) {
    stashedFiles.value.splice(index, 1)
  }
}

const { goBack } = useSmartBack(`/groups/${route.query.groupId}`)

useHead({
  title: computed(() => t('expenses.addNew')),
})

definePageMeta({
  middleware: 'auth',
})
</script>
