<template>
  <UModal
    v-model:open="isOpen"
    :dismissible="!isSubmitting"
    :close="!isSubmitting"
    :title="$t('recurring.approveTitle')"
    :description="`${instance.templateTitle} · ${formatDateString(instance.periodDate)}`"
    :content="{ onCloseAutoFocus: restoreLostFocus }"
    :ui="{ description: 'wrap-break-word' }"
  >
    <template #body>
      <div class="space-y-5">
        <div class="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <UFormField
            :label="$t('expenses.amount')"
            name="amount"
            required
          >
            <UInput
              :model-value="fieldValue('amount', amount)"
              type="text"
              inputmode="decimal"
              :placeholder="$t('expenses.enterAmount')"
              class="w-full"
              :ui="{ base: 'tabular-nums' }"
              @focus="startEditing('amount', amount)"
              @update:model-value="onAmountInput"
              @blur="stopEditing"
            >
              <template #leading>
                <span
                  class="text-muted"
                  aria-hidden="true"
                >€</span>
              </template>
            </UInput>
          </UFormField>
          <UFormField
            :label="$t('recurring.expenseDate')"
            name="expenseDate"
            required
          >
            <UiInputDate
              v-model="expenseDate"
              :label="$t('recurring.expenseDate')"
              size="xl"
            />
          </UFormField>
        </div>

        <!-- Split amounts -->
        <section>
          <div class="flex flex-wrap items-center justify-between gap-x-3 gap-y-1">
            <h3 class="font-display text-lg font-semibold text-highlighted">
              {{ isAliasMode ? $t('expenses.splitBetweenAliases') : $t('expenses.splitBetween') }}
            </h3>
            <UButton
              icon="i-lucide-equal"
              variant="ghost"
              color="neutral"
              size="sm"
              class="-ms-3 max-w-full sm:ms-0"
              :disabled="splitMillisList.length < 2 || amountMillis === 0"
              @click="splitEqually"
            >
              {{ $t('expenses.splitEqually') }}
            </UButton>
          </div>

          <ExpensesSplitSummary
            v-if="hasKnownPeople"
            class="mt-3"
            :segments="shareSegments"
            :total="amountMillis"
            :has-amount="amountMillis > 0"
            :message-id="splitMessageId"
          />
          <!-- A bar of unknown parts says nothing, so only the words stay -->
          <p
            v-else
            :id="splitMessageId"
            role="status"
            class="mt-2 text-sm font-medium"
            :class="splitsError ? 'text-error' : 'text-success'"
          >
            {{ splitsError ?? (amountMillis > 0 ? $t('expenses.splitsBalanced') : '') }}
          </p>

          <ul class="mt-2 divide-y divide-default">
            <!-- The basis is in rem, so with enlarged text the field drops below the name -->
            <li
              v-for="row in splitRows"
              :key="row.key"
              class="flex min-h-14 flex-wrap items-center justify-end gap-x-3 gap-y-2 py-2"
            >
              <ExpensesSplitPerson
                class="flex-[1_1_9rem]"
                :name="row.name"
                :people="row.people"
                :is-current-user="row.isCurrentUser"
                :detail="shareDetail(row.split.splitAmount)"
              />
              <UInput
                :model-value="fieldValue(row.key, row.split.splitAmount)"
                type="text"
                inputmode="decimal"
                size="lg"
                class="w-32 max-w-full shrink-0"
                :ui="{ base: 'text-end tabular-nums ps-6 pe-3', leading: 'ps-2.5' }"
                :aria-label="`${row.name}: ${$t('expenses.amount')}`"
                :aria-describedby="splitMessageId"
                :aria-invalid="remainingMillis < 0 || undefined"
                @focus="startEditing(row.key, row.split.splitAmount)"
                @update:model-value="raw => onSplitInput(row.split, raw)"
                @blur="stopEditing"
              >
                <template #leading>
                  <span
                    class="text-muted"
                    aria-hidden="true"
                  >€</span>
                </template>
              </UInput>
            </li>
          </ul>
        </section>
      </div>

      <!-- In the body, so that with enlarged text the buttons scroll away instead of covering the fields.
           On phones they stack, with the main one on top. -->
      <div class="mt-6 flex w-full flex-col-reverse gap-2 sm:flex-row sm:justify-end">
        <UButton
          color="neutral"
          variant="ghost"
          size="lg"
          :disabled="isSubmitting"
          class="justify-center"
          @click="onReject"
        >
          {{ $t('recurring.reject') }}
        </UButton>
        <UButton
          size="lg"
          :loading="isSubmitting"
          :disabled="isSubmitting || !!splitsError"
          class="justify-center"
          @click="onApprove"
        >
          {{ $t('recurring.approve') }}
        </UButton>
      </div>
    </template>
  </UModal>
</template>

<script setup lang="ts">
import type { DeepReadonly } from 'vue'
import type { SplitPersonInfo } from '~/components/expenses/SplitPerson.vue'
import type { ShareSegment } from '~/components/ui/ShareBar.vue'
import type { RecurringExpenseInstance, ApproveRecurringExpenseInstanceRequest, GroupMember, Alias } from '~/types/domain'
import { formatAmount, formatCurrency, splitMillis, fromMillis, toMillis } from '~/utils/currency'

const props = defineProps<{
  instance: DeepReadonly<RecurringExpenseInstance>
  groupId: string
  /** Everyone in the group, for names and colors */
  members: GroupMember[]
}>()

const emit = defineEmits<{
  approved: [instanceId: string, payload: ApproveRecurringExpenseInstanceRequest]
  rejected: [instanceId: string]
}>()

const { t } = useI18n()
const { user } = useAuth()
const { registerPeople, personSlot } = useGroupPeople(() => props.groupId)

const isOpen = defineModel<boolean>('open', { default: true })

const isSubmitting = ref(false)

const splitMessageId = useId()

const amount = ref('')
const expenseDate = ref<string | null>(null)

interface EditableSplit {
  userId: string
  splitAmount: number
}
interface EditableAliasSplit {
  aliasId: string
  splitAmount: number
}

const splits = ref<EditableSplit[]>([])
const aliasSplits = ref<EditableAliasSplit[]>([])

const aliases = ref<Alias[]>([])

// One flag for alias mode: the instance carries alias splits (fallback to
// fetched aliases in case the payload omits them).
const isAliasMode = computed(() => (props.instance.aliasSplits?.length ?? 0) > 0 || aliases.value.length > 0)

// --- Initialize form state from the instance when it opens ------------------

watch(() => props.instance, async (instance) => {
  if (!instance) return

  amount.value = String(instance.amount ?? '')
  expenseDate.value = instance.periodDate

  if ((instance.aliasSplits?.length ?? 0) > 0) {
    aliasSplits.value = (instance.aliasSplits ?? []).map(s => ({
      aliasId: s.aliasId ?? '',
      splitAmount: Number(s.splitAmount) || 0,
    }))
    splits.value = []
  }
  else {
    splits.value = (instance.splits ?? []).map(s => ({
      userId: s.userId ?? '',
      splitAmount: Number(s.splitAmount) || 0,
    }))
    aliasSplits.value = []
  }
}, { immediate: true })

const { fetchAliases } = useAliases()

onMounted(async () => {
  if (!isAliasMode.value) return
  try {
    aliases.value = await fetchAliases(props.groupId) || []
    // Subgroups also list members whose account was deleted, which the member list leaves out
    registerPeople([...aliases.value.flatMap(alias => alias.members ?? []), ...props.members])
  }
  catch {
    // Names fall back to "Unknown member" — non-fatal
  }
})

// --- Split rows --------------------------------------------------------------

/** One line of the split: a member, or a subgroup with its members. */
interface SplitRow {
  key: string
  name: string
  people: SplitPersonInfo[]
  isCurrentUser: boolean
  /** The editable split itself, so its amount field can write to it */
  split: EditableSplit | EditableAliasSplit
}

const aliasRows = computed<SplitRow[]>(() => aliasSplits.value.map((split) => {
  const alias = aliases.value.find(a => a.id === split.aliasId)
  return {
    key: split.aliasId,
    name: alias?.name || t('recurring.unknownMember'),
    people: (alias?.members ?? []).map(person => ({ ...person, id: person.id ?? '', slot: personSlot(person.id) })),
    isCurrentUser: false,
    split,
  }
}))

const toMemberRow = (split: EditableSplit): SplitRow => {
  const member = props.members.find(m => m.userId === split.userId)
  return {
    key: split.userId,
    name: member ? `${member.user.firstName} ${member.user.lastName ?? ''}`.trim() : t('recurring.unknownMember'),
    people: member ? [{ ...member.user, id: split.userId, slot: personSlot(split.userId) }] : [],
    isCurrentUser: split.userId === user.value?.id,
    split,
  }
}

// In the order of the member list, like the expense forms; people who have left come last
const memberRows = computed<SplitRow[]>(() => {
  const position = (userId: string): number => {
    const index = props.members.findIndex(member => member.userId === userId)
    return index === -1 ? props.members.length : index
  }
  return [...splits.value].sort((a, b) => position(a.userId) - position(b.userId)).map(toMemberRow)
})

const splitRows = computed(() => isAliasMode.value ? aliasRows.value : memberRows.value)

const hasKnownPeople = computed(() => splitRows.value.some(row => row.people.length > 0))

const shareSegments = computed<ShareSegment[]>(() => splitRows.value.map(row => ({
  key: row.key,
  name: isAliasMode.value ? row.name : (row.people[0]?.firstName || row.name),
  amount: toMillis(row.split.splitAmount),
  slots: row.people.length > 0 ? row.people.map(person => person.slot) : [null],
})))

// The share as a percentage, so uneven splits are easy to compare
const shareDetail = (splitAmount: number): string => {
  if (amountMillis.value === 0 || !splitAmount) return ''
  return `${parseFloat((toMillis(splitAmount) / amountMillis.value * 100).toFixed(1))}%`
}

// --- Amount fields -----------------------------------------------------------

// Amounts are formatted only while their field is not being edited, so the
// formatting does not fight the typing.
const editingField = ref<string | null>(null)
const editingValue = ref('')

const fieldValue = (field: string, value: string | number): string => {
  if (editingField.value === field) return editingValue.value
  return value === '' ? '' : formatAmount(value)
}

const startEditing = (field: string, value: string | number): void => {
  editingField.value = field
  editingValue.value = String(value)
}

const stopEditing = (): void => {
  editingField.value = null
}

// Phones in many languages offer only a comma as the decimal key
const normalizeAmount = (raw: string): string => raw.replace(/,/g, '.').replace(/[^\d.]/g, '')

const onAmountInput = (raw: string): void => {
  editingValue.value = raw
  amount.value = normalizeAmount(raw)
}

const onSplitInput = (split: EditableSplit | EditableAliasSplit, raw: string): void => {
  editingValue.value = raw
  split.splitAmount = Number(normalizeAmount(raw)) || 0
}

// --- Totals ------------------------------------------------------------------

const amountMillis = computed(() => toMillis(amount.value ?? ''))

const activeSplits = computed(() => isAliasMode.value ? aliasSplits.value : splits.value)

const splitMillisList = computed(() => activeSplits.value.map(s => toMillis(s.splitAmount ?? 0)))

const splitTotalMillis = computed(() => splitMillisList.value.reduce((total, m) => total + m, 0))

const splitTotal = computed(() => fromMillis(splitTotalMillis.value))

const remainingMillis = computed(() => amountMillis.value - splitTotalMillis.value)

// Block approval client-side when edited splits don't sum to the amount —
// same inline feedback pattern as RecurringExpenseForm's validation.
// Only enforced when an amount is entered; an empty amount defers to the backend.
const splitsError = computed<string | null>(() => {
  if (amountMillis.value === 0 || remainingMillis.value === 0) return null
  return t('expenses.splitTotalMustEqual', {
    total: formatCurrency(splitTotal.value, { fullPrecision: true }),
    amount: formatCurrency(fromMillis(amountMillis.value), { fullPrecision: true }),
  })
})

// --- Split actions -----------------------------------------------------------

const splitEqually = (): void => {
  if (amountMillis.value === 0) return
  const shares = splitMillis(amountMillis.value, activeSplits.value.length)
  activeSplits.value.forEach((s, i) => {
    s.splitAmount = fromMillis(shares[i] ?? 0)
  })
}

// --- Actions -----------------------------------------------------------------

const onApprove = async (): Promise<void> => {
  isSubmitting.value = true
  try {
    const payload: ApproveRecurringExpenseInstanceRequest = {
      amount: amount.value || null,
      expenseDate: expenseDate.value ?? null,
    }

    if (isAliasMode.value) {
      payload.aliasSplits = aliasSplits.value
        .map(s => ({ aliasId: s.aliasId ?? '', splitAmount: s.splitAmount || 0 }))
        .filter(s => s.splitAmount > 0 && s.aliasId !== '')
    }
    else {
      payload.splits = splits.value
        .map(s => ({ userId: s.userId ?? '', splitAmount: s.splitAmount || 0 }))
        .filter(s => s.splitAmount > 0 && s.userId !== '')
    }

    emit('approved', props.instance.id, payload)
  }
  finally {
    isSubmitting.value = false
  }
}

const onReject = async (): Promise<void> => {
  emit('rejected', props.instance.id)
}
</script>
