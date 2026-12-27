<template>
  <div class="mx-auto w-full max-w-2xl py-6 sm:py-8">
    <UiCardHeader
      size="lg"
      :title="title"
      :back-to="`/groups/${groupId}/recurring`"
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
          :to="`/groups/${groupId}/members`"
          class="font-medium text-highlighted underline underline-offset-4"
        >
          {{ $t('groups.finalizeAliases') }}
        </ULink>
      </template>
    </UAlert>

    <UCard>
      <UForm
        :state="model"
        :validate="validate"
        @submit="onSubmit"
        @error="onSubmitError"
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
              :model-value="displayValue('amount', enteredAmount)"
              type="text"
              inputmode="decimal"
              :placeholder="$t('expenses.enterAmount')"
              class="w-full"
              :ui="{ base: 'py-3 ps-[min(2.75rem,15vw)] font-display text-[length:min(1.875rem,9vw)] leading-tight font-semibold text-highlighted placeholder:text-[length:min(1.25rem,5vw)] placeholder:font-normal' }"
              @focus="onAmountFocus('amount', enteredAmount)"
              @update:model-value="v => onAmountInput('amount', v)"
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
            class="sm:col-span-2"
            :label="$t('expenses.whoPaid')"
            name="paidByUserId"
            required
          >
            <USelect
              v-model="model.paidByUserId"
              :items="payerOptions"
              :placeholder="$t('expenses.selectWhoPaid')"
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
            :total="amountMillis"
            :has-amount="amountMillis > 0"
            :error="splitError"
            :refused="isSplitRefused"
            :message-id="splitMessageId"
          />

          <ul
            v-if="splitRows.length > 0"
            class="mt-1.5 divide-y divide-default"
          >
            <ExpensesSplitRow
              v-for="row in splitRows"
              :key="row.id"
              :person="row"
              :value="displayValue('split-' + row.id, splitOf(row.id).splitAmount)"
              :included="splitOf(row.id).included"
              :described-by="splitMessageId"
              :invalid="isSplitRefused"
              @toggle="included => toggleSplit(row.id, included)"
              @focus="onAmountFocus('split-' + row.id, splitOf(row.id).splitAmount)"
              @input="raw => onSplitAmountInput('split-' + row.id, raw, splitOf(row.id), () => trackEdited(row.id))"
              @blur="onAmountBlur"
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
            v-if="orphanedTotalMillis > 0"
            class="mt-2 text-sm text-warning"
          >
            {{ $t('expenses.orphanedSplitsRedistributed', { amount: formatCurrency(fromMillis(orphanedTotalMillis), { fullPrecision: true }) }) }}
          </p>
        </section>

        <section class="mt-5 border-t border-default pt-5">
          <h2 class="mb-4 font-display text-xl font-semibold text-highlighted">
            {{ $t('recurring.scheduleSection') }}
          </h2>
          <RecurringRecurrenceBuilder
            v-model="recurrenceSpec"
            :group-id="groupId"
          />
          <UFormField
            name="requiresApproval"
            class="mt-6"
          >
            <USwitch
              v-model="model.requiresApproval"
              :label="$t('recurring.requiresApproval')"
              :description="$t('recurring.requiresApprovalDescription')"
              :ui="{ wrapper: 'min-w-0', label: 'wrap-break-word', description: 'wrap-break-word' }"
            />
          </UFormField>
        </section>

        <div :class="isNoteShown ? 'mt-5 border-t border-default pt-5' : 'mt-3 -ms-3'">
          <UFormField
            v-if="isNoteShown"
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
          <UButton
            v-if="!isNoteShown"
            icon="i-lucide-pencil-line"
            size="sm"
            color="neutral"
            variant="ghost"
            @click="openNote"
          >
            {{ $t('expenses.addNote') }}
          </UButton>
        </div>

        <div class="mt-5 flex flex-col gap-1 sm:flex-row-reverse sm:justify-start sm:gap-3">
          <UButton
            type="submit"
            size="lg"
            :loading="loading"
            :disabled="!canSubmit"
            class="justify-center"
          >
            {{ submitLabel }}
          </UButton>
          <UButton
            :label="$t('expenses.cancel')"
            variant="ghost"
            color="neutral"
            size="lg"
            class="justify-center"
            @click="emit('cancel')"
          />
        </div>
      </UForm>
    </UCard>
  </div>
</template>

<script setup lang="ts">
import type { FormErrorEvent } from '@nuxt/ui'
import type { GroupMember } from '~/types/domain'
import { splitMillis, rescaleMillis, fromMillis, toMillis, formatCurrency } from '~/utils/currency'

const props = withDefaults(defineProps<{
  title: string
  submitLabel: string
  groupId: string
  loading?: boolean
  // Splits saved on the template whose member has since left the group.
  // Display-only: rendered as disabled orphan rows, never written into the
  // form model (the backend rejects splits for non-members).
  orphanedSplits?: RecurringFormSplit[]
}>(), {
  orphanedSplits: () => [],
})

export interface RecurringFormSplit {
  userId: string
  included: boolean
  splitAmount: number | null
}

export interface RecurringFormAliasSplit {
  aliasId: string
  included: boolean
  splitAmount: number | null
}

export interface RecurringFormModel {
  templateId?: string
  title: string
  description: string
  amount: string
  paidByUserId: string
  categoryId?: number
  paymentModeId?: number
  requiresApproval: boolean
  splits: RecurringFormSplit[]
  aliasSplits: RecurringFormAliasSplit[]
  recurrence: RecurrenceSpec
}

export interface RecurrenceSpec {
  recurrenceMode: number
  weekdays: number
  dayOfMonth: number | null
  interval: number | null
  anchorDate: string | null
  endDate: string | null
}

export interface RecurringFormPayload {
  expense: {
    title: string
    description: string | null
    amount: number
    categoryId?: number
    paymentModeId?: number
    paidByUserId: string
    requiresApproval: boolean
  }
  recurrence: RecurrenceSpec
  splits?: { userId: string, splitAmount: number }[]
  aliasSplits?: { aliasId: string, splitAmount: number }[]
}

const model = defineModel<RecurringFormModel>({ required: true })

const emit = defineEmits<{
  submit: [payload: RecurringFormPayload]
  cancel: []
}>()

const { t } = useI18n()
const { user } = useAuth()
const { fetchGroup, fetchGroupMembers, currentGroup } = useGroups()
const { aliases, fetchAliases } = useAliases()
const { categories, isLoading: isLoadingCategories } = useCategories()
const { paymentModes, isLoading: isLoadingPaymentModes } = usePaymentModes()

const isLoadingMembers = ref(false)
const groupMembers = ref<GroupMember[]>([])

const group = computed(() =>
  currentGroup.value?.id === props.groupId ? currentGroup.value : null)

const isAliasMode = computed(() => !!group.value?.useAliases)
const aliasSetupFinalized = computed(() => !!group.value?.aliasSetupFinalized)
const canCreateTemplate = computed(() => !isAliasMode.value || aliasSetupFinalized.value)

const recurrenceSpec = computed({
  get: () => model.value.recurrence,
  set: (value: RecurrenceSpec) => {
    model.value.recurrence = value
  },
})

// --- Amount input handling (same conventions as ExpensesExpenseForm) ---------

const parseAmount = (raw: string | null | undefined): number | null => {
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

const handleAmountInput = (raw: string, field: string, target: RecurringFormSplit | RecurringFormAliasSplit | null, onChange?: () => void): void => {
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
// formatted value doesn't fight typing while the field is focused.
const editingField = ref<string | null>(null)
const editingValue = ref<string>('')

const displayValue = (id: string, numericVal: string | number | null | undefined): string =>
  editingField.value === id
    ? editingValue.value
    : (numericVal == null ? '' : formatAmount(numericVal))

const onAmountFocus = (id: string, numericVal: string | number | null | undefined): void => {
  editingField.value = id
  editingValue.value = numericVal == null ? '' : String(numericVal)
}

const onAmountInput = (field: string, raw: string): void => {
  editingValue.value = raw
  handleAmountInput(raw, field, null)
}

const onSplitAmountInput = (id: string, raw: string, target: RecurringFormSplit | RecurringFormAliasSplit, onChange?: () => void): void => {
  editingValue.value = raw
  handleAmountInput(raw, 'splitAmount', target, onChange)
}

const onAmountBlur = (): void => {
  editingField.value = null
  editingValue.value = ''
}

// An amount of zero is one still to be entered, so the field shows its placeholder
const enteredAmount = computed(() => Number(model.value.amount) ? model.value.amount : null)

// --- Split calculations ------------------------------------------------------

const amountMillis = computed(() => toMillis(model.value.amount ?? ''))

const activeSplits = computed(() =>
  isAliasMode.value ? model.value.aliasSplits : model.value.splits)

const includedSplits = computed(() => activeSplits.value.filter(s => s.included))

const splitTotalMillis = computed(() =>
  activeSplits.value
    .filter(s => s.included)
    .reduce((total, s) => total + toMillis(s.splitAmount ?? 0), 0))

const remainingMillis = computed(() => amountMillis.value - splitTotalMillis.value)

const splitTotal = computed(() => fromMillis(splitTotalMillis.value))

// Sum of amounts saved for members who have since left the group — shown once
// below the rows as the amount that was redistributed to remaining members.
const orphanedTotalMillis = computed(() =>
  props.orphanedSplits.reduce((total, s) => total + toMillis(s.splitAmount ?? 0), 0))

// Returns a LIVE reference into model.value.splits, creating the entry if
// missing so v-model mutations in the template are never silently lost.
const splitByUser = (userId: string): RecurringFormSplit => {
  let s = model.value.splits.find(x => x.userId === userId)
  if (!s) {
    s = { userId, included: false, splitAmount: 0 }
    model.value.splits.push(s)
  }
  return s
}

const splitByAlias = (aliasId: string): RecurringFormAliasSplit => {
  let s = model.value.aliasSplits.find(x => x.aliasId === aliasId)
  if (!s) {
    s = { aliasId, included: false, splitAmount: 0 }
    model.value.aliasSplits.push(s)
  }
  return s
}

const assignShares = (splits: (RecurringFormSplit | RecurringFormAliasSplit)[], sharesMillis: number[]): void => {
  splits.forEach((s, i) => {
    s.splitAmount = fromMillis(sharesMillis[i] ?? 0)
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

const lastModifiedEntityId = ref<string | null>(null)

const trackUser = (userId: string): void => {
  lastModifiedEntityId.value = userId
}

const trackAlias = (aliasId: string): void => {
  lastModifiedEntityId.value = aliasId
}

// Toggle-off: rescale remaining included to keep the total (preserves ratios).
// Toggle-on: give the new participant an equal share, rescale others to fit.
const handleSplitToggle = (userId: string, included: boolean): void => {
  const split = splitByUser(userId)
  split.included = included

  if (!model.value.amount) return
  const includedList = model.value.splits.filter(s => s.included)
  if (includedList.length === 0) return

  if (included) {
    const perPerson = Math.floor(amountMillis.value / includedList.length)
    split.splitAmount = fromMillis(perPerson)
    const others = includedList.filter(s => s.userId !== userId)
    if (others.length > 0) {
      const otherCurrent = others.map(s => toMillis(s.splitAmount ?? 0))
      const rescaled = redistributeMillis(otherCurrent, amountMillis.value - perPerson)
      assignShares(others, rescaled)
    }
  }
  else {
    const currentMillis = includedList.map(s => toMillis(s.splitAmount ?? 0))
    const rescaled = redistributeMillis(currentMillis, amountMillis.value)
    assignShares(includedList, rescaled)
  }
}

const handleAliasSplitToggle = (aliasId: string, included: boolean): void => {
  const split = splitByAlias(aliasId)
  split.included = included

  if (!model.value.amount) return
  const includedList = model.value.aliasSplits.filter(s => s.included)
  if (includedList.length === 0) return

  if (included) {
    const perAlias = Math.floor(amountMillis.value / includedList.length)
    split.splitAmount = fromMillis(perAlias)
    const others = includedList.filter(s => s.aliasId !== aliasId)
    if (others.length > 0) {
      const otherCurrent = others.map(s => toMillis(s.splitAmount ?? 0))
      const rescaled = redistributeMillis(otherCurrent, amountMillis.value - perAlias)
      assignShares(others, rescaled)
    }
  }
  else {
    const currentMillis = includedList.map(s => toMillis(s.splitAmount ?? 0))
    const rescaled = redistributeMillis(currentMillis, amountMillis.value)
    assignShares(includedList, rescaled)
  }
}

const splitEqually = (): void => {
  const included = activeSplits.value.filter(s => s.included)
  if (included.length === 0 || amountMillis.value === 0) return
  const shares = splitMillis(amountMillis.value, included.length)
  assignShares(included, shares)
}

// --- Group data --------------------------------------------------------------

const loadGroupData = async (): Promise<void> => {
  if (!props.groupId) return

  isLoadingMembers.value = true
  try {
    await fetchGroup(props.groupId)
    const members = await fetchGroupMembers(props.groupId) || []
    groupMembers.value = members

    if (isAliasMode.value) {
      await fetchAliases(props.groupId)
    }

    if (!model.value.paidByUserId) {
      const currentUserMember = members.find(m => m.userId === user.value?.id)
      if (currentUserMember) {
        model.value.paidByUserId = user.value!.id
      }
      else if (members.length > 0) {
        model.value.paidByUserId = members[0]!.userId
      }
    }
  }
  catch (error: unknown) {
    console.error('Failed to load group data:', error)
  }
  finally {
    isLoadingMembers.value = false
  }
}

onMounted(async () => {
  await loadGroupData()
})

// Re-sync splits with the current member/alias list — preserves existing
// splits, drops ones for removed entities, adds zero-entries for newcomers.
watch([groupMembers, aliases], (): void => {
  if (isAliasMode.value) {
    if (aliases.value.length > 0) updateSplits()
    return
  }
  if (groupMembers.value.length > 0) updateSplits()
}, { immediate: true })

const updateSplits = (): void => {
  if (isAliasMode.value) {
    updateAliasSplits()
    return
  }
  updateUserSplits()
}

const updateUserSplits = (): void => {
  const members = groupMembers.value

  const byId = new Map(model.value.splits.map(s => [s.userId, s]))
  model.value.splits = members.map((m) => {
    const existing = byId.get(m.userId)
    if (existing) return existing
    // New entries start included with an equal share when the amount is known
    const included = amountMillis.value > 0
    const share = included ? Math.floor(amountMillis.value / members.length) : 0
    return { userId: m.userId, included, splitAmount: fromMillis(share) }
  })

  rescaleIncluded()
}

const updateAliasSplits = (): void => {
  const aliasList = aliases.value

  const byId = new Map(model.value.aliasSplits.map(s => [s.aliasId, s]))
  model.value.aliasSplits = aliasList.map((a) => {
    const existing = byId.get(a.id)
    if (existing) return existing
    const included = amountMillis.value > 0
    const share = included ? Math.floor(amountMillis.value / aliasList.length) : 0
    return { aliasId: a.id, included, splitAmount: fromMillis(share) }
  })

  rescaleIncluded()
}

// After re-sync, included splits should sum exactly to the amount.
const rescaleIncluded = (): void => {
  const included = activeSplits.value.filter(s => s.included)
  if (amountMillis.value === 0 || included.length === 0) return
  // Respect a manual edit the user just made
  const lastModified = included.find(s =>
    (isAliasMode.value
      ? (s as RecurringFormAliasSplit).aliasId
      : (s as RecurringFormSplit).userId) === lastModifiedEntityId.value)
  if (lastModified) return

  const currentTotalMillis = included.reduce((total, s) => total + toMillis(s.splitAmount ?? 0), 0)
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

// Names and placeholders wrap, so enlarged text stays readable on a phone
const WRAPPING_SELECT = {
  value: 'overflow-visible text-start whitespace-normal',
  placeholder: 'overflow-visible text-start whitespace-normal',
}

// --- Select options ----------------------------------------------------------

interface SelectOption {
  value: string | number
  label: string
}

// Payer is always a group member (user) — in alias-mode groups the backend
// resolves the payer's alias server-side, so `paidByUserId` is always a user guid.
const payerOptions = computed<SelectOption[]>(() => {
  return groupMembers.value.map(member => ({
    value: member.userId,
    label: `${member.user.firstName} ${member.user.lastName}`,
  }))
})

const categoryOptions = computed<SelectOption[]>(() => {
  return categories.value.map(category => ({
    value: Number(category.id),
    label: category.name,
  }))
})

const paymentModeOptions = computed<SelectOption[]>(() => {
  return paymentModes.value.map(mode => ({
    value: Number(mode.id),
    label: mode.name,
  }))
})

// --- Split rows and share bar -------------------------------------------------

const splitOf = (id: string): RecurringFormSplit | RecurringFormAliasSplit =>
  isAliasMode.value ? splitByAlias(id) : splitByUser(id)

const toggleSplit = (id: string, included: boolean): void =>
  isAliasMode.value ? handleAliasSplitToggle(id, included) : handleSplitToggle(id, included)

const trackEdited = (id: string): void =>
  isAliasMode.value ? trackAlias(id) : trackUser(id)

const { registerPeople, personSlot } = useGroupPeople(() => props.groupId)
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

// The share as a percentage, so uneven splits are easy to compare
const shareDetail = (id: string): string => {
  const split = splitOf(id)
  if (!split.included || amountMillis.value === 0 || !split.splitAmount) return ''
  return `${parseFloat((toMillis(split.splitAmount) / amountMillis.value * 100).toFixed(1))}%`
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
    }))
  }
  return aliases.value.map(alias => ({
    id: alias.id,
    name: alias.name,
    people: aliasPeople(alias.id),
    isCurrentUser: false,
    detail: shareDetail(alias.id),
  }))
})

// The parts of the bar, in the unit the split is entered in
const shareSegments = computed(() => {
  const shares = new Map(activeSplits.value
    .filter(split => split.included)
    .map(split => ['aliasId' in split ? split.aliasId : split.userId, toMillis(split.splitAmount ?? 0)]))
  return splitRows.value.map(row => ({
    key: row.id,
    name: isAliasMode.value ? row.name : (row.people[0]?.firstName || row.name),
    amount: shares.get(row.id) ?? 0,
    slots: row.people.length > 0 ? row.people.map(person => person.slot) : [null],
  }))
})

// Being over or short is explained next to the bar. This is for the problems that a
// difference does not explain: nobody included.
const splitError = computed(() => {
  const isEmpty = includedSplits.value.length === 0
  if (!isEmpty) return null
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

// --- Note ------------------------------------------------------------------------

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

// --- Validation --------------------------------------------------------------

interface ValidationError {
  name: string
  message: string
}

const validate = (): ValidationError[] => {
  const errors: ValidationError[] = []
  if (!model.value.title?.trim()) {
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

  if (includedSplits.value.length === 0) {
    errors.push({ name: 'splits', message: t('expenses.atLeastOneSplit', { entity: splitEntityLabel }) })
  }
  else if (model.value.amount && remainingMillis.value !== 0) {
    errors.push({
      name: 'splits',
      message: t('expenses.splitTotalMustEqual', {
        total: formatCurrency(splitTotal.value, { fullPrecision: true }),
        amount: formatCurrency(parseFloat(model.value.amount), { fullPrecision: true }),
      }),
    })
  }

  if (!model.value.recurrence.anchorDate) {
    errors.push({ name: 'recurrence.anchorDate', message: t('recurring.anchorDateRequired') })
  }

  return errors
}

const canSubmit = computed(() => canCreateTemplate.value)

// --- Submit ------------------------------------------------------------------

const onSubmit = (): void => {
  const payload: RecurringFormPayload = {
    expense: {
      title: model.value.title?.trim() ?? '',
      description: model.value.description || null,
      amount: parseAmount(model.value.amount) ?? 0,
      categoryId: model.value.categoryId || undefined,
      paymentModeId: model.value.paymentModeId || undefined,
      paidByUserId: model.value.paidByUserId,
      requiresApproval: model.value.requiresApproval,
    },
    recurrence: { ...model.value.recurrence },
  }

  if (isAliasMode.value) {
    payload.aliasSplits = model.value.aliasSplits
      .filter(s => s.included)
      .map(s => ({ aliasId: s.aliasId, splitAmount: Number(s.splitAmount) || 0 }))
      .filter(s => s.splitAmount > 0)
  }
  else {
    payload.splits = model.value.splits
      .filter(s => s.included)
      .map(s => ({ userId: s.userId, splitAmount: Number(s.splitAmount) || 0 }))
      .filter(s => s.splitAmount > 0)
  }

  emit('submit', payload)
}
</script>
