<template>
  <div class="mx-auto w-full max-w-2xl">
    <UiCardHeader
      size="lg"
      :title="title"
      :back-to="effectiveGroupId ? `/groups/${effectiveGroupId}` : '/groups'"
      class="mb-4"
    />
    <UAlert
      v-if="isAliasMode && !aliasSetupFinalized"
      color="warning"
      variant="soft"
      icon="i-lucide-alert-triangle"
      :title="$t('groups.aliasSetupNotFinalized')"
      class="mb-4"
    >
      <template #description>
        <ULink
          :to="`/groups/${effectiveGroupId}/members`"
          class="font-medium text-highlighted underline underline-offset-4"
        >
          {{ $t('groups.finalizeAliases') }}
        </ULink>
      </template>
    </UAlert>

    <UCard>
      <UForm
        ref="form"
        :state="model"
        :validate="validate"
        @submit="onSubmit"
        @error="onSubmitError"
      >
        <fieldset
          :disabled="readOnly"
          class="min-w-0"
        >
          <div class="grid grid-cols-1 gap-4 sm:grid-cols-2 sm:gap-5">
            <UFormField
              class="sm:col-span-2"
              :label="$t('expenses.amount')"
              name="amount"
              required
            >
              <!-- The sizes are capped by the screen width, so enlarged text does not cut the amount off -->
              <UInput
                ref="amountField"
                :model-value="displayValue('amount', model.amount)"
                type="text"
                inputmode="decimal"
                :placeholder="$t('expenses.enterAmount')"
                class="w-full"
                :ui="{ base: 'py-3 ps-[min(2.75rem,15vw)] font-display text-[length:min(1.875rem,9vw)] leading-tight font-semibold text-highlighted placeholder:text-[length:min(1.25rem,5vw)] placeholder:font-normal' }"
                @focus="onAmountFocus('amount', model.amount)"
                @update:model-value="v => onAmountInput('amount', v, 'amount')"
                @blur="onAmountBlur"
              >
                <template #leading>
                  <span
                    class="font-display text-[length:min(1.875rem,9vw)] leading-tight font-semibold text-muted"
                    aria-hidden="true"
                  >€</span>
                </template>
              </UInput>
            </UFormField>
            <UFormField
              class="sm:col-span-2"
              :label="$t('expenses.expenseTitle')"
              name="title"
              required
            >
              <UInput
                v-model="model.title"
                :placeholder="$t('expenses.enterTitle')"
                class="w-full"
                maxlength="255"
              />
            </UFormField>
            <UFormField
              v-if="!preSelectedGroupId"
              class="sm:col-span-2"
              :label="$t('expenses.group')"
              name="groupId"
              required
            >
              <USelect
                v-model="model.groupId"
                :items="groupOptions"
                :placeholder="$t('expenses.selectGroup')"
                :loading="isLoadingGroups"
                :ui="WRAPPING_SELECT"
                class="w-full"
              />
            </UFormField>
            <UFormField
              :label="$t('expenses.whoPaid')"
              name="paidByUserId"
              required
            >
              <USelect
                v-model="model.paidByUserId"
                :items="memberOptions"
                :placeholder="$t('expenses.selectWhoPaid')"
                :disabled="!model.groupId"
                :loading="isLoadingMembers"
                :ui="WRAPPING_SELECT"
                class="w-full"
              >
                <!-- The value slot, because the leading slot only leaves room for one icon -->
                <template
                  v-if="payer"
                  #default
                >
                  <span class="flex min-w-0 items-center gap-2">
                    <UserAvatar
                      :user="payer"
                      :person-slot="payer.slot"
                      size="xs"
                      class="shrink-0"
                      aria-hidden="true"
                    />
                    <span class="min-w-0 text-start whitespace-normal wrap-break-word">{{ payer.name }}</span>
                  </span>
                </template>
              </USelect>
            </UFormField>
            <UFormField
              :label="$t('expenses.date')"
              name="expenseDate"
              required
            >
              <UiInputDate
                v-model="model.expenseDate"
                size="xl"
                :label="$t('expenses.date')"
                :disabled="readOnly"
              />
            </UFormField>
            <!-- Side by side on a phone too, until enlarged text needs the room -->
            <div class="grid grid-cols-[repeat(auto-fit,minmax(min(100%,8.5rem),1fr))] items-end gap-x-3 gap-y-4 sm:col-span-2 sm:gap-x-5">
              <UFormField
                :label="$t('expenses.category')"
                name="categoryId"
                required
              >
                <USelect
                  v-model="model.categoryId"
                  :items="categoryOptions"
                  :placeholder="$t('expenses.choose')"
                  :loading="isLoadingCategories"
                  :ui="WRAPPING_SELECT"
                  class="w-full"
                />
              </UFormField>
              <UFormField
                :label="$t('expenses.paymentMethod')"
                name="paymentModeId"
                required
              >
                <USelect
                  v-model="model.paymentModeId"
                  :items="paymentModeOptions"
                  :placeholder="$t('expenses.choose')"
                  :loading="isLoadingPaymentModes"
                  :ui="WRAPPING_SELECT"
                  class="w-full"
                />
              </UFormField>
            </div>
          </div>

          <section
            ref="splitSection"
            class="mt-5 border-t border-default pt-5"
          >
            <div class="flex flex-wrap items-center justify-between gap-x-3 gap-y-1">
              <h2 class="font-display text-xl font-semibold text-highlighted">
                {{ $t('expenses.splitBetween') }}
              </h2>
              <UButton
                v-if="!readOnly"
                icon="i-lucide-equal"
                variant="ghost"
                color="neutral"
                size="sm"
                class="-ms-3 sm:ms-0"
                :disabled="includedSplits.length < 2 || amountMillis === 0"
                @click="splitEqually"
              >
                {{ $t('expenses.splitEqually') }}
              </UButton>
            </div>

            <ExpensesSplitSummary
              v-if="splitRows.length > 0"
              class="mt-3"
              :segments="shareSegments"
              :total="splitMode === 'percentage' ? 100 : amountMillis"
              :percentage="splitMode === 'percentage'"
              :has-amount="amountMillis > 0"
              :error="splitError"
              :refused="isSplitRefused"
              :message-id="splitMessageId"
            />

            <!-- Styled as the app's segmented control: one track, the chosen option filled -->
            <URadioGroup
              v-if="!readOnly"
              :model-value="splitMode"
              :items="modeOptions"
              variant="card"
              indicator="hidden"
              orientation="horizontal"
              class="mt-3 w-full"
              :aria-label="$t('expenses.splitMode')"
              :ui="SEGMENTED_CONTROL"
              @update:model-value="(v) => onModeChange(v as SplitMode)"
            />

            <p
              v-if="!effectiveGroupId"
              class="mt-4 text-sm text-muted"
            >
              {{ $t('expenses.selectGroup') }}
            </p>
            <ul
              v-if="splitRows.length > 0"
              class="mt-1.5 divide-y divide-default"
            >
              <ExpensesSplitRow
                v-for="row in splitRows"
                :key="row.id"
                :person="row"
                :value="splitMode === 'percentage'
                  ? displayValue('pct-' + row.id, splitOf(row.id).splitPercentage)
                  : displayValue('split-' + row.id, splitOf(row.id).splitAmount)"
                :included="splitOf(row.id).included"
                :percentage="splitMode === 'percentage'"
                :input-disabled="splitMode === 'percentage' && (amountMillis === 0 || isSingleIncluded)"
                :described-by="splitMessageId"
                :invalid="isSplitRefused"
                @toggle="included => toggleSplit(row.id, included)"
                @focus="splitMode === 'percentage'
                  ? onAmountFocus('pct-' + row.id, splitOf(row.id).splitPercentage)
                  : onAmountFocus('split-' + row.id, splitOf(row.id).splitAmount)"
                @input="raw => splitMode === 'percentage'
                  ? onPercentageInput(splitOf(row.id), raw)
                  : onAmountInput('split-' + row.id, raw, 'splitAmount', splitOf(row.id), () => trackEdited(row.id))"
                @blur="splitMode === 'percentage' ? onPercentageBlur(splitOf(row.id)) : onAmountBlur()"
              />
              <!-- Saved shares of people who have since left the group: shown only,
                   never written into the form model -->
              <template v-if="!isAliasMode">
                <ExpensesSplitRow
                  v-for="orphan in orphanedSplits"
                  :key="'orphan-' + orphan.userId"
                  :person="{ name: $t('recurring.unknownMember'), people: [], detail: $t('expenses.leftGroup') }"
                  :value="displayValue('orphan-' + orphan.userId, orphan.splitAmount)"
                  departed
                />
              </template>
            </ul>
            <p
              v-if="!readOnly && orphanedTotalMillis > 0"
              class="mt-2 text-sm text-warning"
            >
              {{ $t('expenses.orphanedSplitsRedistributed', { amount: formatCurrency(fromMillis(orphanedTotalMillis), { fullPrecision: true }) }) }}
            </p>
          </section>

          <div
            v-if="isNoteShown"
            class="mt-5 border-t border-default pt-5"
          >
            <UFormField
              :label="$t('expenses.description')"
              name="description"
            >
              <UTextarea
                ref="noteField"
                v-model="model.description"
                :placeholder="$t('expenses.enterDescription')"
                :rows="2"
                :ui="{ base: 'field-sizing-content min-h-18' }"
                class="w-full"
              />
            </UFormField>
          </div>
        </fieldset>

        <!-- Outside the fieldset, so a receipt can still be opened from a read-only expense -->
        <div
          v-if="!readOnly || receiptImageUrl"
          class="mt-4"
        >
          <input
            ref="attachmentInput"
            type="file"
            accept=".jpg,.jpeg,.png,.webp,.heic,.heif,.pdf"
            class="hidden"
            @change="onAttachmentSelected"
          >
          <div class="flex flex-wrap gap-2">
            <UButton
              v-if="!readOnly"
              icon="i-lucide-image-plus"
              size="sm"
              color="neutral"
              variant="soft"
              @click="attachmentInput?.click()"
            >
              {{ $t('expenses.attachments.add') }}
            </UButton>
            <UButton
              v-if="!readOnly && !isNoteShown"
              icon="i-lucide-pencil-line"
              size="sm"
              color="neutral"
              variant="ghost"
              @click="openNote"
            >
              {{ $t('expenses.addNote') }}
            </UButton>
            <UButton
              v-if="receiptImageUrl"
              icon="i-lucide-image"
              size="sm"
              color="neutral"
              variant="ghost"
              @click="isReceiptPreviewOpen = true"
            >
              {{ $t('expenses.viewReceipt') }}
            </UButton>
          </div>
          <div
            v-if="selectedFiles.length > 0"
            class="mt-3"
          >
            <p class="text-sm text-muted">
              {{ $t('expenses.attachments.selectedFiles', { count: selectedFiles.length }) }}
            </p>
            <ul class="divide-y divide-default">
              <li
                v-for="(file, index) in selectedFiles"
                :key="file.name + index"
                class="flex items-center gap-3 py-2"
              >
                <UIcon
                  name="i-lucide-paperclip"
                  class="size-4 shrink-0 text-muted"
                  aria-hidden="true"
                />
                <span class="min-w-0 flex-1 text-sm wrap-anywhere">{{ file.name }}</span>
                <UButton
                  icon="i-lucide-x"
                  variant="ghost"
                  color="neutral"
                  size="sm"
                  square
                  :aria-label="`${$t('expenses.attachments.removeFile')}: ${file.name}`"
                  @click="removeSelectedFile(index)"
                />
              </li>
            </ul>
          </div>
        </div>

        <!-- The header's back button is the way out of a read-only expense -->
        <div
          v-if="!readOnly"
          class="mt-5 flex flex-wrap gap-x-2 gap-y-1 sm:flex-row-reverse sm:gap-3"
        >
          <UTooltip
            :text="splitMode === 'percentage' && !isPercentageBalanced ? $t('expenses.saveDisabledTooltip') : undefined"
            :disabled="splitMode !== 'percentage' || isPercentageBalanced"
          >
            <UButton
              type="submit"
              size="lg"
              :loading="loading"
              :disabled="!canSubmit"
              class="basis-full justify-center sm:basis-auto"
            >
              {{ submitLabel }}
            </UButton>
          </UTooltip>
          <UButton
            v-if="showAddMore"
            type="submit"
            :name="ADD_MORE_BUTTON"
            size="lg"
            color="neutral"
            variant="ghost"
            :loading="loading"
            :disabled="!canSubmit"
            class="grow justify-center sm:grow-0"
          >
            {{ $t('expenses.addAndAddMore') }}
          </UButton>
          <UButton
            :label="$t('expenses.cancel')"
            variant="ghost"
            color="neutral"
            size="lg"
            class="grow justify-center sm:grow-0"
            @click="goBack"
          />
        </div>
      </UForm>
    </UCard>
    <UiReceiptPreviewModal
      v-model="isReceiptPreviewOpen"
      :image-url="receiptImageUrl"
    />
  </div>
</template>

<script setup lang="ts">
import type { FormErrorEvent, FormSubmitEvent } from '@nuxt/ui'
import type { GroupMember, CreateExpenseSplit, CreateExpenseAliasSplit, SplitMode } from '~/types/domain'

const { t } = useI18n()

const props = withDefaults(defineProps<{
  title: string
  submitLabel: string
  loading?: boolean
  readOnly?: boolean
  preSelectedGroupId?: string | null
  showAddMore?: boolean
  expenseId?: string | null
  // Splits saved on the expense whose member has since left the group.
  // Display-only: rendered as disabled orphan rows, never written into the
  // form model (the backend rejects splits for non-members).
  orphanedSplits?: ExpenseFormSplit[]
}>(), {
  orphanedSplits: () => [],
})

interface ExpenseFormSplit {
  userId: string
  included: boolean
  splitAmount: number | null
  splitPercentage?: number | null
}

interface ExpenseFormAliasSplit {
  aliasId: string
  // Names the row when the alias itself is gone (read-only view only)
  aliasName?: string
  included: boolean
  splitAmount: number | null
  splitPercentage?: number | null
}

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
  splits?: ExpenseFormSplit[]
  aliasSplits?: ExpenseFormAliasSplit[]
  splitMode?: SplitMode
}

const model = defineModel<ExpenseFormModel>({ default: () => ({}) })

const emit = defineEmits<{
  submit: [payload: CreateExpensePayload]
  addMore: [payload: CreateExpensePayload]
  cancel: []
  addAttachment: [file: File]
  removeAttachment: [file: File]
}>()

interface CreateExpensePayload {
  groupId: string
  expenseData: {
    title: string | null
    description: string | null
    amount: number
    paidByUserId: string | null
    expenseDate: string | null
    categoryId: number | undefined
    paymentModeId: number | undefined
    splits?: CreateExpenseSplit[]
    aliasSplits?: CreateExpenseAliasSplit[]
  }
}

const { receiptImageUrl } = useReceiptScan()
const isReceiptPreviewOpen = ref(false)
const isEditMode = computed(() => !!model.value?.expenseId)

// Attachment upload — the form only picks the file and emits it; the parent
// page owns the upload (it has the expenseId in edit mode).
const attachmentInput = ref<HTMLInputElement | null>(null)
const selectedFiles = ref<File[]>([])

const onAttachmentSelected = (event: Event): void => {
  const target = event.target as HTMLInputElement
  const file = target.files?.[0]
  if (!file) return

  if (isEditMode.value) {
    emit('addAttachment', file)
    target.value = ''
    return
  }

  selectedFiles.value.push(file)
  emit('addAttachment', file)
  target.value = ''
}

const removeSelectedFile = (index: number): void => {
  const file = selectedFiles.value[index]
  if (!file) return

  selectedFiles.value.splice(index, 1)
  emit('removeAttachment', file)
  void restoreLostFocus()
}

const { user } = useAuth()
const { groups, fetchGroups, fetchGroup, currentGroup, fetchGroupMembers, isLoading: isLoadingGroups } = useGroups()
const { aliases, fetchAliases } = useAliases()
const { categories, isLoading: isLoadingCategories } = useCategories()
const { paymentModes, isLoading: isLoadingPaymentModes } = usePaymentModes()

// Amount input handling --------------------------------------------------------

/**
 * Normalize an amount string:
 * - comma is always treated as the decimal separator, translated to a dot
 * - any thousands separators / non-numeric characters are stripped
 * - only one decimal separator is allowed; a second separator stops parsing
 * - amounts are positive here, so no leading minus support needed
 *
 * The rule for a second separator is "keep the first separator, drop everything
 * after the second one". This means typing "10.5.2" becomes "10.5" rather than
 * jumping to "1052".
 */
const parseAmount = (raw: string | null | undefined): number | null => {
  if (raw === '' || raw === null || raw === undefined) return null

  // First, translate comma to dot so both behave as the same decimal separator.
  let normalized = String(raw).replace(/,/g, '.')

  // Strip every character that isn't a digit or a dot.
  normalized = normalized.replace(/[^\d.]/g, '')

  // Keep only the first dot; drop everything after a second one.
  const firstDot = normalized.indexOf('.')
  if (firstDot !== -1) {
    const before = normalized.slice(0, firstDot + 1)
    const after = normalized.slice(firstDot + 1).replace(/\./g, '')
    normalized = before + after
  }

  // Remove a trailing dot so the model stays numeric while the user is typing.
  if (normalized.endsWith('.')) normalized = normalized.slice(0, -1)

  const n = Number(normalized)
  if (!Number.isFinite(n) || normalized === '') return null
  return n
}

const handleAmountInput = (raw: string, field: string, target: ExpenseFormSplit | ExpenseFormAliasSplit | null, onChange?: () => void): void => {
  const parsed = parseAmount(raw)

  if (target) {
    ;(target as unknown as Record<string, unknown>)[field] = parsed ?? null
  }
  else {
    ;(model.value as unknown as Record<string, unknown>)[field] = parsed ?? null
    updateSplits()
  }

  onChange?.()
}

// Display formatting is applied on blur, not on every keystroke, so the
// formatted value (e.g. "10.50") doesn't fight typing while the field is focused.
const editingField = ref<string | null>(null) // id string of the field currently being edited
const editingValue = ref<string>('') // raw string shown while editing

const displayValue = (id: string, numericVal: string | number | null | undefined): string =>
  editingField.value === id
    ? editingValue.value
    : (numericVal == null ? '' : formatAmount(numericVal))

const onAmountFocus = (id: string, numericVal: string | number | null | undefined): void => {
  editingField.value = id
  editingValue.value = numericVal == null ? '' : String(numericVal)
}

const onAmountInput = (id: string, raw: string, field: string, target?: ExpenseFormSplit | ExpenseFormAliasSplit | null, onChange?: () => void): void => {
  editingValue.value = raw
  handleAmountInput(raw, field, target ?? null, onChange)
}

const onAmountBlur = (): void => {
  editingField.value = null
  editingValue.value = ''
}

const parsePercentage = (raw: string | null | undefined): number | null => {
  if (raw === '' || raw === null || raw === undefined) return null
  let normalized = String(raw).replace(/,/g, '.')
  normalized = normalized.replace(/[^\d.]/g, '')
  const firstDot = normalized.indexOf('.')
  if (firstDot !== -1) {
    const before = normalized.slice(0, firstDot + 1)
    const after = normalized.slice(firstDot + 1).replace(/\./g, '')
    normalized = before + after
  }
  if (normalized.endsWith('.')) normalized = normalized.slice(0, -1)
  const n = Number(normalized)
  if (!Number.isFinite(n) || normalized === '') return null
  return n
}

const onPercentageInput = (split: ExpenseFormSplit | ExpenseFormAliasSplit, raw: string): void => {
  editingValue.value = raw
  const parsed = parsePercentage(raw)
  split.splitPercentage = parsed ?? null
}

const onPercentageBlur = (split: ExpenseFormSplit | ExpenseFormAliasSplit): void => {
  if (split.splitPercentage === null || split.splitPercentage === undefined) {
    editingField.value = null
    editingValue.value = ''
    return
  }
  if (split.splitPercentage < 0.01) split.splitPercentage = 0.01
  if (split.splitPercentage > 100) split.splitPercentage = 100
  split.splitPercentage = Math.round(split.splitPercentage * 100) / 100
  editingField.value = null
  editingValue.value = ''
}

const onModeChange = (newMode: SplitMode): void => {
  const oldMode = splitMode.value
  if (oldMode === newMode) return

  // amounts → percentage: snapshot exact amounts, convert to percentages
  if (oldMode !== 'percentage' && newMode === 'percentage') {
    exactAmountSnapshot.value = new Map()
    includedSplits.value.forEach((s) => {
      const id = isAliasMode.value ? (s as ExpenseFormAliasSplit).aliasId : (s as ExpenseFormSplit).userId
      exactAmountSnapshot.value!.set(id, toMillis(s.splitAmount ?? 0))
    })
    const amounts = includedSplits.value.map(s => toMillis(s.splitAmount ?? 0))
    const pcts = amountsToPercentages(amounts, amountMillis.value)
    includedSplits.value.forEach((s, i) => {
      s.splitPercentage = pcts[i] ?? 0
    })
  }

  // percentage → amounts: restore snapshot (lossless) or compute from percentages
  if (oldMode === 'percentage' && newMode === 'amounts') {
    if (exactAmountSnapshot.value && exactAmountSnapshot.value.size > 0) {
      includedSplits.value.forEach((s) => {
        const id = isAliasMode.value ? (s as ExpenseFormAliasSplit).aliasId : (s as ExpenseFormSplit).userId
        const snapshotted = exactAmountSnapshot.value!.get(id)
        if (snapshotted !== undefined) s.splitAmount = fromMillis(snapshotted)
      })
    }
    else {
      const pcts = includedSplits.value.map(s => s.splitPercentage ?? 0)
      const shares = distributeByPercentages(pcts, amountMillis.value)
      includedSplits.value.forEach((s, i) => {
        s.splitAmount = fromMillis(shares[i] ?? 0)
      })
    }
  }

  splitMode.value = newMode
  model.value.splitMode = newMode
}

const isLoadingMembers = ref(false)
const groupMembers = ref<GroupMember[]>([])

const splitMode = ref<SplitMode>(model.value.splitMode ?? 'amounts')
const exactAmountSnapshot = ref<Map<string, number> | null>(null)

const group = computed(() => {
  if (props.preSelectedGroupId) {
    return currentGroup.value?.id === props.preSelectedGroupId ? currentGroup.value : null
  }
  return groups.value.find(g => g.id === model.value.groupId) || null
})

const isAliasMode = computed(() => !!group.value?.useAliases)
const aliasSetupFinalized = computed(() => !!group.value?.aliasSetupFinalized)
const canCreateExpense = computed(() => !isAliasMode.value || aliasSetupFinalized.value)

const modeOptions = computed(() => [
  { value: 'amounts', label: t('expenses.splitModeAmounts') },
  { value: 'percentage', label: t('expenses.splitModePercentage') },
])

const activeSplitList = computed(() => isAliasMode.value ? (model.value.aliasSplits ?? []) : (model.value.splits ?? []))
const includedSplits = computed(() => activeSplitList.value.filter(s => s.included))

const percentageSum = computed(() =>
  includedSplits.value.reduce((sum, s) => sum + (s.splitPercentage ?? 0), 0),
)

const isPercentageBalanced = computed(() =>
  splitMode.value !== 'percentage' || Math.abs(percentageSum.value - 100) < 0.01,
)

const isSingleIncluded = computed(() => includedSplits.value.length === 1)

// Enforce single-participant 100% in percentage mode — covers toggle, mode-switch, and member-load paths
watch(isSingleIncluded, (single) => {
  if (single && splitMode.value === 'percentage' && includedSplits.value.length === 1) {
    includedSplits.value[0]!.splitPercentage = 100
  }
})

const percentageAmounts = computed(() => {
  if (splitMode.value !== 'percentage' || amountMillis.value === 0) return {}
  const pcts = includedSplits.value.map(s => s.splitPercentage ?? 0)
  const shares = distributeByPercentages(pcts, amountMillis.value)
  const map: Record<string, number> = {}
  includedSplits.value.forEach((s, i) => {
    const key = isAliasMode.value ? (s as ExpenseFormAliasSplit).aliasId : (s as ExpenseFormSplit).userId
    map[key] = fromMillis(shares[i] ?? 0)
  })
  return map
})

const percentageAmountFor = (id: string): number => percentageAmounts.value[id] ?? 0

const canSubmit = computed(() => {
  if (!canCreateExpense.value) return false
  if (splitMode.value === 'percentage' && !isPercentageBalanced.value) return false
  return true
})

// Tracks the last entity to manually edit a split, so "Distribute Remaining"
// can avoid re-adjusting the value they just set.
const lastModifiedEntityId = ref<string | null>(null)

// Assigns per-user shares (in millis) back onto the split records.
const assignShares = (splits: (ExpenseFormSplit | ExpenseFormAliasSplit)[], sharesMillis: number[]): void => {
  splits.forEach((s, i) => {
    s.splitAmount = fromMillis(sharesMillis[i] ?? 0)
  })
}

const assignEqualPercentages = (splits: (ExpenseFormSplit | ExpenseFormAliasSplit)[]): void => {
  const percentages = equalPercentages(splits.length)
  splits.forEach((s, i) => {
    s.splitPercentage = percentages[i] ?? 0
  })
}

// Rescale to target, but re-equalize if the current values were a fair-remainder
// equal split (differ by ≤1 millicent) — otherwise proportional scaling would
// turn [23.334, 23.333] into [35.001, 34.999] instead of [35, 35].
const redistributeMillis = (currentMillis: number[], targetMillis: number): number[] => {
  if (currentMillis.length === 0) return []
  const spread = Math.max(...currentMillis) - Math.min(...currentMillis)
  return spread <= 1
    ? splitMillis(targetMillis, currentMillis.length)
    : rescaleMillis(currentMillis, targetMillis)
}

// Names and placeholders wrap, so enlarged text stays readable on a phone
const WRAPPING_SELECT = {
  value: 'overflow-visible text-start whitespace-normal',
  placeholder: 'overflow-visible text-start whitespace-normal',
}

// The options have a rem basis, so enlarged text stacks them instead of breaking the words
const SEGMENTED_CONTROL = {
  fieldset: 'flex-wrap gap-1 rounded-3xl bg-accented p-1',
  item: 'flex-[1_1_7rem] items-center justify-center rounded-3xl border-0 px-3 py-2 text-default cursor-pointer has-data-[state=checked]:bg-inverted has-data-[state=checked]:text-inverted has-focus-visible:outline-2 has-focus-visible:outline-offset-2 has-focus-visible:outline-primary',
  label: 'text-inherit',
}

// Select options ---------------------------------------------------------------

interface SelectOption {
  value: string | number
  label: string
}

const groupOptions = computed<SelectOption[]>(() => {
  return groups.value.map(g => ({
    value: g.id,
    label: g.name,
  }))
})

// Saved splits of since-deleted aliases only get a row when nothing can be re-saved
const aliasRows = computed(() => {
  if (!props.readOnly) return aliases.value
  const listed = new Set(aliases.value.map(a => a.id))
  const departed = (model.value.aliasSplits ?? [])
    .filter(s => s.aliasName && !listed.has(s.aliasId))
    .map(s => ({ id: s.aliasId, name: s.aliasName!, isSingleton: false }))
  return [...aliases.value, ...departed]
})

const memberOptions = computed<SelectOption[]>(() => {
  return groupMembers.value.map(member => ({
    value: member.userId,
    label: `${member.user.firstName} ${member.user.lastName}`,
  }))
})

const categoryOptions = computed<SelectOption[]>(() => {
  return categories.value.map(category => ({
    value: category.id,
    label: category.name,
  }))
})

const paymentModeOptions = computed<SelectOption[]>(() => {
  return paymentModes.value.map(mode => ({
    value: mode.id,
    label: mode.name,
  }))
})

// Split calculations -----------------------------------------------------------

// Totals in integer millicents — the source of truth for balance comparisons.
// Summing per-split millis (not millis-of-sum) avoids FP drift entirely.
const amountMillis = computed(() => toMillis(model.value.amount ?? ''))

// Clear the exact-amount snapshot when the amount changes in percentage mode,
// so the percentage→exact transition computes from percentages (not stale amounts).
watch(amountMillis, () => {
  if (splitMode.value === 'percentage') {
    exactAmountSnapshot.value = null
  }
})

const activeSplits = computed(() =>
  isAliasMode.value ? (model.value.aliasSplits ?? []) : (model.value.splits ?? []),
)

const splitTotalMillis = computed(() =>
  activeSplits.value
    .filter(s => s.included)
    .reduce((t, s) => t + toMillis(s.splitAmount ?? 0), 0),
)

const remainingMillis = computed(() => amountMillis.value - splitTotalMillis.value)

// Float projections kept for user-facing formatting only — never for comparisons.
const splitTotal = computed(() => fromMillis(splitTotalMillis.value))

// Sum of amounts saved for members who have since left the group — shown once
// below the rows as the amount that was redistributed to remaining members.
const orphanedTotalMillis = computed(() =>
  props.orphanedSplits.reduce((total, s) => total + toMillis(s.splitAmount ?? 0), 0))

// Returns a LIVE reference into model.value.splits, creating the entry if
// missing so v-model mutations in the template are never silently lost.
const splitByUser = (userId: string): ExpenseFormSplit => {
  if (!model.value.splits) model.value.splits = []
  let s = model.value.splits.find(x => x.userId === userId)
  if (!s) {
    s = { userId, included: false, splitAmount: 0 }
    model.value.splits.push(s)
  }
  return s
}

const getSplitPercentage = (userId: string): number => {
  const split = splitByUser(userId)
  const amount = parseFloat(model.value.amount ?? '') || 0
  if (amount === 0 || !split.splitAmount) return 0
  const pct = (Number(split.splitAmount) / amount) * 100
  return parseFloat(pct.toFixed(1))
}

const trackUser = (userId: string): void => {
  lastModifiedEntityId.value = userId
}

// Split actions ----------------------------------------------------------------

// Toggle-off: rescale remaining included to keep the total (preserves ratios).
// Toggle-on:  give the new member an equal share, rescale others to fit.
const handleSplitToggle = (userId: string, included: boolean): void => {
  const split = splitByUser(userId)
  split.included = included

  if (splitMode.value === 'percentage') {
    if (!included) {
      split.splitPercentage = null
      // Rescale remaining participants proportionally to sum to 100
      const remainingSplits = includedSplits.value.filter(s => (s as ExpenseFormSplit).userId !== userId)
      if (remainingSplits.length > 0) {
        const currentSum = remainingSplits.reduce((s, x) => s + (x.splitPercentage ?? 0), 0)
        if (currentSum > 0) {
          const rescaled = remainingSplits.map(s => Math.round(((s.splitPercentage ?? 0) / currentSum) * 100 * 100) / 100)
          const rescaledSum = rescaled.reduce((a, b) => a + b, 0)
          const residual = Math.round((100 - rescaledSum) * 100) / 100
          rescaled[0] = Math.round((rescaled[0]! + residual) * 100) / 100
          remainingSplits.forEach((s, i) => {
            s.splitPercentage = rescaled[i] ?? 0
          })
        }
        else {
          const pcts = equalPercentages(remainingSplits.length)
          remainingSplits.forEach((s, i) => {
            s.splitPercentage = pcts[i] ?? 0
          })
        }
      }
    }
    else {
      const remaining = 100 - includedSplits.value.reduce((s, x) => s + (x.splitPercentage ?? 0), 0)
      if (remaining > 0) {
        split.splitPercentage = Math.max(0.01, Math.round(remaining * 100) / 100)
      }
      else {
        const n = includedSplits.value.length
        const pcts = equalPercentages(n)
        includedSplits.value.forEach((s, i) => {
          s.splitPercentage = pcts[i] ?? 0
        })
      }
    }
    return
  }

  // Existing exact-mode logic (unchanged)
  if (!model.value.amount) return
  if (!included) split.splitAmount = 0
  const includedSplitsList = model.value.splits!.filter(s => s.included)
  if (includedSplitsList.length === 0) return
  if (included) {
    const perPerson = Math.floor(amountMillis.value / includedSplitsList.length)
    split.splitAmount = fromMillis(perPerson)
    const others = includedSplitsList.filter(s => s.userId !== userId)
    if (others.length > 0) {
      const otherCurrent = others.map(s => toMillis(s.splitAmount ?? 0))
      const rescaled = redistributeMillis(otherCurrent, amountMillis.value - perPerson)
      assignShares(others, rescaled)
    }
  }
  else {
    const currentMillis = includedSplitsList.map(s => toMillis(s.splitAmount ?? 0))
    const rescaled = redistributeMillis(currentMillis, amountMillis.value)
    assignShares(includedSplitsList, rescaled)
  }
}

const splitEqually = (): void => {
  if (splitMode.value === 'percentage') {
    const splits = isAliasMode.value ? model.value.aliasSplits : model.value.splits
    if (!splits) return
    const included = splits.filter(s => s.included)
    if (included.length === 0) return
    const pcts = equalPercentages(included.length)
    included.forEach((s, i) => {
      s.splitPercentage = pcts[i] ?? 0
    })
    return
  }

  if (!model.value.amount) return

  if (isAliasMode.value) {
    if (!model.value.aliasSplits) return
    const included = model.value.aliasSplits.filter(s => s.included)
    if (included.length === 0) return
    const shares = splitMillis(amountMillis.value, included.length)
    assignShares(included, shares)
    return
  }

  if (!model.value.splits) return
  const included = model.value.splits.filter(s => s.included)
  if (included.length === 0) return
  const shares = splitMillis(amountMillis.value, included.length)
  assignShares(included, shares)
}

// Alias split helpers ----------------------------------------------------------

const splitByAlias = (aliasId: string): ExpenseFormAliasSplit => {
  if (!model.value.aliasSplits) model.value.aliasSplits = []
  let s = model.value.aliasSplits.find(x => x.aliasId === aliasId)
  if (!s) {
    s = { aliasId, included: false, splitAmount: 0 }
    model.value.aliasSplits.push(s)
  }
  return s
}

const getAliasSplitPercentage = (aliasId: string): number => {
  const split = splitByAlias(aliasId)
  const amount = parseFloat(model.value.amount ?? '') || 0
  if (amount === 0 || !split.splitAmount) return 0
  const pct = (Number(split.splitAmount) / amount) * 100
  return parseFloat(pct.toFixed(1))
}

const trackAlias = (aliasId: string): void => {
  lastModifiedEntityId.value = aliasId
}

const handleAliasSplitToggle = (aliasId: string, included: boolean): void => {
  const split = splitByAlias(aliasId)
  split.included = included

  if (splitMode.value === 'percentage') {
    if (!included) {
      split.splitPercentage = null
      // Rescale remaining participants proportionally to sum to 100
      const remainingSplits = includedSplits.value.filter(s => (s as ExpenseFormAliasSplit).aliasId !== aliasId)
      if (remainingSplits.length > 0) {
        const currentSum = remainingSplits.reduce((s, x) => s + (x.splitPercentage ?? 0), 0)
        if (currentSum > 0) {
          const rescaled = remainingSplits.map(s => Math.round(((s.splitPercentage ?? 0) / currentSum) * 100 * 100) / 100)
          const rescaledSum = rescaled.reduce((a, b) => a + b, 0)
          const residual = Math.round((100 - rescaledSum) * 100) / 100
          rescaled[0] = Math.round((rescaled[0]! + residual) * 100) / 100
          remainingSplits.forEach((s, i) => {
            s.splitPercentage = rescaled[i] ?? 0
          })
        }
        else {
          const pcts = equalPercentages(remainingSplits.length)
          remainingSplits.forEach((s, i) => {
            s.splitPercentage = pcts[i] ?? 0
          })
        }
      }
    }
    else {
      const remaining = 100 - includedSplits.value.reduce((s, x) => s + (x.splitPercentage ?? 0), 0)
      if (remaining > 0) {
        split.splitPercentage = Math.max(0.01, Math.round(remaining * 100) / 100)
      }
      else {
        const n = includedSplits.value.length
        const pcts = equalPercentages(n)
        includedSplits.value.forEach((s, i) => {
          s.splitPercentage = pcts[i] ?? 0
        })
      }
    }
    return
  }

  // Existing exact-mode logic (unchanged)
  if (!model.value.amount) return
  if (!included) split.splitAmount = 0
  const includedSplitsList = model.value.aliasSplits!.filter(s => s.included)
  if (includedSplitsList.length === 0) return
  if (included) {
    const perAlias = Math.floor(amountMillis.value / includedSplitsList.length)
    split.splitAmount = fromMillis(perAlias)
    const others = includedSplitsList.filter(s => s.aliasId !== aliasId)
    if (others.length > 0) {
      const otherCurrent = others.map(s => toMillis(s.splitAmount ?? 0))
      const rescaled = redistributeMillis(otherCurrent, amountMillis.value - perAlias)
      assignShares(others, rescaled)
    }
  }
  else {
    const currentMillis = includedSplitsList.map(s => toMillis(s.splitAmount ?? 0))
    const rescaled = redistributeMillis(currentMillis, amountMillis.value)
    assignShares(includedSplitsList, rescaled)
  }
}

// Group members ---------------------------------------------------------------

const applyDefaultPayer = (): void => {
  if (model.value.paidByUserId) return
  const currentUserMember = groupMembers.value.find(m => m.userId === user.value?.id)
  model.value.paidByUserId = (currentUserMember ?? groupMembers.value[0])?.userId
}

const loadGroupData = async (groupId: string): Promise<void> => {
  if (!groupId) {
    groupMembers.value = []
    return
  }

  isLoadingMembers.value = true
  try {
    const members = await fetchGroupMembers(groupId)
    groupMembers.value = members || []

    if (isAliasMode.value) {
      await fetchAliases(groupId)
    }

    applyDefaultPayer()
  }
  catch (error: unknown) {
    console.error('Failed to load group members:', error)
  }
  finally {
    isLoadingMembers.value = false
  }
}

watch(
  () => model.value.groupId,
  async (newGroupId: string | undefined) => {
    if (!newGroupId) return
    await fetchGroup(newGroupId)
    await loadGroupData(newGroupId)
  },
  { immediate: true },
)

// Re-sync splits with the current member/alias list whenever it changes —
// preserves existing splits, drops ones for removed entities,
// adds zero-entries for newcomers.
watch([groupMembers, aliases], (): void => {
  if (isAliasMode.value) {
    if (aliases.value && aliases.value.length > 0) updateSplits()
    return
  }
  if (groupMembers.value && groupMembers.value.length > 0) updateSplits()
}, { immediate: true })

// Split rows and share bar ------------------------------------------------------

const splitOf = (id: string): ExpenseFormSplit | ExpenseFormAliasSplit =>
  isAliasMode.value ? splitByAlias(id) : splitByUser(id)

const toggleSplit = (id: string, included: boolean): void =>
  isAliasMode.value ? handleAliasSplitToggle(id, included) : handleSplitToggle(id, included)

const trackEdited = (id: string): void =>
  isAliasMode.value ? trackAlias(id) : trackUser(id)

const { registerPeople, personSlot } = useGroupPeople(() => props.preSelectedGroupId || model.value.groupId)
// Subgroups also list members whose account was deleted, which the member list leaves out
watch([groupMembers, aliases], () => registerPeople([
  ...(isAliasMode.value ? aliases.value.flatMap(alias => alias.members ?? []) : []),
  ...groupMembers.value,
]))

const memberPeople = computed(() => groupMembers.value.map(member => ({
  ...member.user,
  id: member.userId,
  name: `${member.user.firstName} ${member.user.lastName ?? ''}`.trim(),
  slot: personSlot(member.userId),
})))

const payer = computed(() => memberPeople.value.find(person => person.id === model.value.paidByUserId))

// The other way to read a share: its percentage next to an amount, and the reverse
const shareDetail = (id: string): string => {
  const split = splitOf(id)
  if (!split.included || amountMillis.value === 0) return ''
  if (splitMode.value === 'percentage') return formatCurrency(percentageAmountFor(id), { fullPrecision: true })
  return split.splitAmount ? `${isAliasMode.value ? getAliasSplitPercentage(id) : getSplitPercentage(id)}%` : ''
}

const shareWarning = (id: string): string => {
  const split = splitOf(id)
  const isTooSmall = splitMode.value === 'percentage' && amountMillis.value > 0
    && split.included && (split.splitPercentage ?? 0) > 0 && percentageAmountFor(id) === 0
  return isTooSmall ? t('expenses.shareTooSmall') : ''
}

const aliasPeople = (aliasId: string) =>
  (aliases.value.find(alias => alias.id === aliasId)?.members ?? [])
    .map(member => ({ ...member, id: member.id ?? '', slot: personSlot(member.id) }))

// One shape for both kinds of group: a person, or a subgroup with its people
const splitRows = computed(() => {
  if (!isAliasMode.value) {
    return memberPeople.value.map(person => ({
      id: person.id,
      name: person.name,
      people: [person],
      isCurrentUser: person.id === user.value?.id,
      detail: shareDetail(person.id),
      warning: shareWarning(person.id),
    }))
  }
  return aliasRows.value.map(alias => ({
    id: alias.id,
    name: alias.name,
    people: aliasPeople(alias.id),
    isCurrentUser: false,
    detail: shareDetail(alias.id),
    warning: shareWarning(alias.id),
  }))
})

// The parts of the bar, in the unit the split is entered in
const shareSegments = computed(() => {
  const shares = new Map(activeSplits.value
    .filter(split => split.included)
    .map(split => ['aliasId' in split ? split.aliasId : split.userId, splitMode.value === 'percentage' ? (split.splitPercentage ?? 0) : toMillis(split.splitAmount ?? 0)]))
  const segments = splitRows.value.map(row => ({
    key: row.id,
    name: isAliasMode.value ? row.name : (row.people[0]?.firstName || row.name),
    amount: shares.get(row.id) ?? 0,
    slots: row.people.length > 0 ? row.people.map(person => person.slot) : [null],
  }))
  // A read-only expense still includes the shares of people who left. While editing,
  // their part has already been handed to the others.
  const departed = props.readOnly
    ? props.orphanedSplits.map(split => ({ key: `orphan-${split.userId}`, name: t('expenses.leftGroup'), amount: toMillis(split.splitAmount ?? 0), slots: [null] }))
    : []
  return [...segments, ...departed]
})

// Being over or short is explained next to the bar. This is for the problem that a
// difference does not explain: nobody included.
const splitError = computed(() => {
  if (includedSplits.value.length > 0) return null
  return validate().find(error => error.name === 'splits')?.message ?? null
})

const splitSection = useTemplateRef('splitSection')
const splitMessageId = useId()

// True from a refused save until the split changes: while someone is correcting it,
// the message must not interrupt them on every key.
const isSplitRefused = ref(false)
watch([shareSegments, amountMillis], () => {
  isSplitRefused.value = false
})

const onSubmitError = async (event: FormErrorEvent): Promise<void> => {
  // Taken away first, so a second refusal is announced again
  isSplitRefused.value = false
  await nextTick()
  isSplitRefused.value = event.errors.some(error => error.name === 'splits')
  await focusFirstError(splitSection.value)
}

// Note ------------------------------------------------------------------------

// Few expenses need a note, so an empty one is folded away. Once shown it stays:
// clearing the text must not remove the field someone is typing in.
const isNoteShown = ref(false)
watch(() => model.value.description, (description) => {
  if (description) isNoteShown.value = true
}, { immediate: true })

const noteField = useTemplateRef('noteField')
const openNote = async (): Promise<void> => {
  isNoteShown.value = true
  await nextTick()
  noteField.value?.textareaRef?.focus()
}

// Validation ------------------------------------------------------------------

interface ValidationError {
  name: string
  message: string
}

const validate = (): ValidationError[] => {
  const errors: ValidationError[] = []
  if (!props.preSelectedGroupId && !model.value.groupId) {
    errors.push({ name: 'groupId', message: t('expenses.groupRequired') })
  }
  if (!model.value.title) {
    errors.push({ name: 'title', message: t('expenses.titleRequired') })
  }
  if (!model.value.amount) {
    errors.push({ name: 'amount', message: t('expenses.amountRequired') })
  }
  if (!model.value.paidByUserId) {
    errors.push({ name: 'paidByUserId', message: t('expenses.paidByRequired') })
  }
  if (!model.value.categoryId) {
    errors.push({ name: 'categoryId', message: t('expenses.categoryRequired') })
  }
  if (!model.value.paymentModeId) {
    errors.push({ name: 'paymentModeId', message: t('expenses.paymentModeRequired') })
  }

  const splitEntityLabel = isAliasMode.value ? t('expenses.alias') : t('expenses.person')

  if (activeSplitList.value.length === 0 || activeSplitList.value.filter(s => s.included).length === 0) {
    errors.push({ name: 'splits', message: t('expenses.atLeastOneSplit', { entity: splitEntityLabel }) })
  }
  // Percentage mode saves amounts recalculated from the percentages, so splitAmount is stale there
  else if (splitMode.value !== 'percentage' && model.value.amount && remainingMillis.value !== 0) {
    errors.push({
      name: 'splits',
      message: t('expenses.splitTotalMustEqual', {
        total: formatCurrency(splitTotal.value, { fullPrecision: true }),
        amount: formatCurrency(parseFloat(model.value.amount), { fullPrecision: true }),
      }),
    })
  }

  if (splitMode.value === 'percentage' && !isPercentageBalanced.value) {
    errors.push({ name: 'splits', message: t('expenses.mustSumTo100') })
  }

  return errors
}

// Merge existing splits with the current member/alias list (keyed by id),
// then either initialize to an equal split (when stuck at zero) or rescale
// proportionally (when the amount changed).
const updateSplits = (): void => {
  // A read-only view shows what was saved: re-syncing would drop departed members'
  // splits and rescale the others.
  if (props.readOnly) return
  if (isAliasMode.value) {
    updateAliasSplits()
    return
  }
  updateUserSplits()
}

const updateUserSplits = (): void => {
  const members = groupMembers.value || []

  const byId = new Map((model.value.splits || []).map(s => [s.userId, s]))
  model.value.splits = members.map(m =>
    byId.get(m.userId) ?? { userId: m.userId, included: !isEditMode.value, splitAmount: 0, splitPercentage: null },
  )

  const included = model.value.splits.filter(s => s.included)
  if (splitMode.value === 'percentage') {
    // Only a new split gets defaults: percentages someone cleared by hand stay cleared
    if (byId.size === 0) assignEqualPercentages(included)
    return
  }
  if (amountMillis.value === 0 || included.length === 0) return

  const currentTotalMillis = included.reduce(
    (s, x) => s + toMillis(x.splitAmount ?? 0),
    0,
  )

  if (currentTotalMillis === 0) {
    assignShares(included, splitMillis(amountMillis.value, included.length))
    return
  }

  if (currentTotalMillis !== amountMillis.value) {
    const rescaled = redistributeMillis(
      included.map(s => toMillis(s.splitAmount ?? 0)),
      amountMillis.value,
    )
    assignShares(included, rescaled)
  }
}

const updateAliasSplits = (): void => {
  const aliasList = aliases.value || []

  const byId = new Map((model.value.aliasSplits || []).map(s => [s.aliasId, s]))
  model.value.aliasSplits = aliasList.map(a =>
    byId.get(a.id) ?? { aliasId: a.id, included: !isEditMode.value, splitAmount: 0, splitPercentage: null },
  )

  const included = model.value.aliasSplits.filter(s => s.included)
  if (splitMode.value === 'percentage') {
    // Only a new split gets defaults: percentages someone cleared by hand stay cleared
    if (byId.size === 0) assignEqualPercentages(included)
    return
  }
  if (amountMillis.value === 0 || included.length === 0) return

  const currentTotalMillis = included.reduce(
    (s, x) => s + toMillis(x.splitAmount ?? 0),
    0,
  )

  if (currentTotalMillis === 0) {
    assignShares(included, splitMillis(amountMillis.value, included.length))
    return
  }

  if (currentTotalMillis !== amountMillis.value) {
    const rescaled = redistributeMillis(
      included.map(s => toMillis(s.splitAmount ?? 0)),
      amountMillis.value,
    )
    assignShares(included, rescaled)
  }
}

// Submit ----------------------------------------------------------------------

const ADD_MORE_BUTTON = 'addMore'

// The pressed button is read from the event and never remembered, so a refused
// "Add & Add More" cannot change what Enter does afterwards.
const onSubmit = (event: FormSubmitEvent<unknown>): void => {
  const isAddMore = event.submitter?.getAttribute('name') === ADD_MORE_BUTTON
  if (isAddMore) emit('addMore', buildExpensePayload())
  else emit('submit', buildExpensePayload())
}

const effectiveGroupId = computed(() => props.preSelectedGroupId || model.value.groupId)

const buildExpensePayload = (): CreateExpensePayload => {
  const payload: CreateExpensePayload = {
    groupId: effectiveGroupId.value!,
    expenseData: {
      title: model.value.title ?? null,
      description: model.value.description || null,
      amount: parseFloat(model.value.amount ?? ''),
      paidByUserId: model.value.paidByUserId ?? null,
      expenseDate: model.value.expenseDate ?? null,
      categoryId: model.value.categoryId || undefined,
      paymentModeId: model.value.paymentModeId || undefined,
    },
  }

  if (isAliasMode.value) {
    const splits = model.value.aliasSplits?.filter(s => s.included) ?? []
    if (splitMode.value === 'percentage') {
      const pcts = splits.map(s => s.splitPercentage ?? 0)
      const shares = distributeByPercentages(pcts, amountMillis.value)
      payload.expenseData.aliasSplits = splits
        .map((s, i) => ({ aliasId: s.aliasId, splitAmount: fromMillis(shares[i] ?? 0) }))
        .filter(s => s.splitAmount > 0)
    }
    else {
      payload.expenseData.aliasSplits = splits
        .map(s => ({ aliasId: s.aliasId, splitAmount: parseFloat(String(s.splitAmount)) || 0 }))
        .filter(s => s.splitAmount > 0)
    }
  }
  else {
    const splits = model.value.splits?.filter(s => s.included) ?? []
    if (splitMode.value === 'percentage') {
      const pcts = splits.map(s => s.splitPercentage ?? 0)
      const shares = distributeByPercentages(pcts, amountMillis.value)
      payload.expenseData.splits = splits
        .map((s, i) => ({ userId: s.userId, splitAmount: fromMillis(shares[i] ?? 0) }))
        .filter(s => s.splitAmount > 0)
    }
    else {
      payload.expenseData.splits = splits
        .map(s => ({ userId: s.userId, splitAmount: parseFloat(String(s.splitAmount)) || 0 }))
        .filter(s => s.splitAmount > 0)
    }
  }

  return payload
}

const form = useTemplateRef('form')
const amountField = useTemplateRef('amountField')

/**
 * Makes the form ready for another expense in the same group and split mode.
 * The page calls this once the current expense is saved.
 *
 * Resets in place instead of remounting: the group, its people and its subgroups
 * are already loaded, so the next expense needs no requests and never shows an
 * empty split. New state in this component that belongs to one expense has to be
 * reset here too.
 */
const startNextExpense = (): void => {
  // Before the values are cleared: leaving a field validates it, and an empty one
  // would show an error on an untouched form.
  amountField.value?.inputRef?.focus()
  // Fields can be edited during the save, and their validation may still be pending.
  // Validating the whole form cancels it, which clearing the errors alone does not.
  void form.value?.validate({ silent: true }).then(() => form.value?.clear())

  Object.assign(model.value, {
    title: '',
    description: '',
    amount: undefined,
    paidByUserId: undefined,
    expenseDate: new Date().toISOString().split('T')[0],
    categoryId: undefined,
    paymentModeId: undefined,
    splits: [],
    aliasSplits: [],
  } satisfies ExpenseFormModel)
  selectedFiles.value = []
  exactAmountSnapshot.value = null
  lastModifiedEntityId.value = null
  isNoteShown.value = false
  isSplitRefused.value = false
  // The amount has focus, possibly since before the save, so it is being edited
  onAmountFocus('amount', undefined)

  // In the same tick, because rendering adds missing people to the split as not included
  applyDefaultPayer()
  updateSplits()
}

defineExpose({ startNextExpense })

const goBack = (): void => {
  emit('cancel')
}

onMounted(async () => {
  try {
    await fetchGroups()
  }
  catch (error: unknown) {
    console.error('Failed to load form data:', error)
  }
})
</script>
