<template>
  <UForm
    :state="model"
    :validate="validate"
    @submit="onSubmit"
  >
    <div class="grid grid-cols-1 gap-5 sm:grid-cols-2">
      <!-- Parties: payer → recipient -->
      <div class="sm:col-span-2">
        <div class="grid grid-cols-1 items-start gap-3 sm:grid-cols-[minmax(0,1fr)_auto_minmax(0,1fr)]">
          <UFormField
            :label="$t('settle.fromLabel')"
            name="from"
            required
          >
            <USelect
              v-model="model.from"
              :items="fromOptions"
              :placeholder="$t('settle.selectFrom')"
              :ui="WRAPPING_SELECT"
              class="w-full"
            >
              <!-- The value slot, because the leading slot only leaves room for one icon -->
              <template
                v-if="peopleOf(model.from).length"
                #default
              >
                <span
                  class="flex min-w-0 items-center gap-x-2 gap-y-1"
                  :class="peopleOf(model.from).length > 1 ? 'flex-wrap' : ''"
                >
                  <span
                    class="flex max-w-full flex-wrap gap-y-1 -space-x-0.5"
                    aria-hidden="true"
                  >
                    <UserAvatar
                      v-for="person in peopleOf(model.from)"
                      :key="person.id"
                      :user="person"
                      :person-slot="personSlot(person.id)"
                      size="xs"
                    />
                  </span>
                  <span class="min-w-0 text-start whitespace-normal wrap-break-word">{{ labelOf(model.from) }}</span>
                </span>
              </template>
            </USelect>
          </UFormField>
          <!-- From sm up the offset is the height of the label, which lines the arrow up with the fields -->
          <UIcon
            name="i-lucide-arrow-right"
            class="size-5 rotate-90 justify-self-center text-muted sm:mt-9 sm:rotate-0"
            aria-hidden="true"
          />
          <UFormField
            :label="$t('settle.toLabel')"
            name="to"
            required
          >
            <USelect
              v-model="model.to"
              :items="toOptions"
              :placeholder="$t('settle.selectTo')"
              :ui="WRAPPING_SELECT"
              class="w-full"
            >
              <!-- The value slot, because the leading slot only leaves room for one icon -->
              <template
                v-if="peopleOf(model.to).length"
                #default
              >
                <span
                  class="flex min-w-0 items-center gap-x-2 gap-y-1"
                  :class="peopleOf(model.to).length > 1 ? 'flex-wrap' : ''"
                >
                  <span
                    class="flex max-w-full flex-wrap gap-y-1 -space-x-0.5"
                    aria-hidden="true"
                  >
                    <UserAvatar
                      v-for="person in peopleOf(model.to)"
                      :key="person.id"
                      :user="person"
                      :person-slot="personSlot(person.id)"
                      size="xs"
                    />
                  </span>
                  <span class="min-w-0 text-start whitespace-normal wrap-break-word">{{ labelOf(model.to) }}</span>
                </span>
              </template>
            </USelect>
          </UFormField>
        </div>
      </div>

      <UFormField
        class="sm:col-span-2"
        :label="$t('settle.amountLabel')"
        name="amount"
        required
      >
        <!-- The sizes are capped by the screen width, so enlarged text does not cut the amount off -->
        <UInput
          :model-value="displayValue('amount', model.amount)"
          type="text"
          inputmode="decimal"
          :placeholder="$t('settle.amountPlaceholder')"
          class="w-full"
          :ui="{ base: 'py-3 ps-[min(2.75rem,15vw)] font-display text-[length:min(1.875rem,9vw)] leading-tight font-semibold text-highlighted' }"
          @focus="onAmountFocus('amount', model.amount)"
          @update:model-value="v => onAmountInput(v)"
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
        :label="$t('settle.paymentModeLabel')"
        name="paymentModeId"
        required
      >
        <USelect
          v-model="model.paymentModeId"
          :items="paymentModeOptions"
          :placeholder="$t('expenses.selectPaymentMethod')"
          :loading="isLoadingPaymentModes"
          class="w-full"
        />
      </UFormField>
      <UFormField
        :label="$t('settle.dateLabel')"
        name="date"
        required
      >
        <UiInputDate
          v-model="model.date"
          size="xl"
          :label="$t('settle.dateLabel')"
        />
      </UFormField>
      <UFormField
        class="sm:col-span-2"
        :label="$t('settle.descriptionLabel')"
        name="description"
      >
        <UTextarea
          v-model="model.description"
          :rows="2"
          class="w-full"
          maxlength="500"
        />
      </UFormField>
    </div>

    <div class="mt-6 flex flex-col-reverse gap-2 sm:flex-row sm:justify-end sm:gap-3">
      <UButton
        :label="$t('common.cancel')"
        variant="ghost"
        color="neutral"
        size="lg"
        class="justify-center"
        @click="emit('cancel')"
      />
      <UButton
        type="submit"
        size="lg"
        :loading="loading"
        class="justify-center"
      >
        <!-- In the slot, because the label prop cuts off text that does not fit -->
        {{ $t('settle.confirmButton') }}
      </UButton>
    </div>
  </UForm>
</template>

<script setup lang="ts">
import type { CreateSettlementRequest, UserBasicInfo } from '~/types/domain'
import { formatAmount } from '~/utils/currency'

interface SettlementPrefill {
  from?: string
  to?: string
  fromAlias?: string
  toAlias?: string
  amount?: number
}

// Structural prop types matching the shape the form actually consumes —
// composable state arrives via readonly() (deep-frozen), so the domain Alias
// type (mutable nested members) can't be used directly here.
interface AliasOption {
  readonly id: string
  readonly name: string
  readonly members?: readonly Partial<UserBasicInfo>[]
}

interface MemberOption {
  readonly userId: string
  readonly user: { readonly firstName?: string | null, readonly lastName?: string | null, readonly hasAvatar?: boolean }
}

interface Props {
  groupId: string
  isAliasMode: boolean
  members: readonly MemberOption[]
  aliases: readonly AliasOption[]
  currentUserId: string
  prefill?: SettlementPrefill
  loading?: boolean
}

const props = withDefaults(defineProps<Props>(), {
  prefill: undefined,
  loading: false,
})

const emit = defineEmits<{
  submit: [payload: CreateSettlementRequest]
  cancel: []
}>()

const { t } = useI18n()
const { paymentModes, isLoading: isLoadingPaymentModes } = usePaymentModes()
const { personSlot } = useGroupPeople(() => props.groupId)

// Form state — dates are plain YYYY-MM-DD strings; the amount stays numeric in
// the model and is only formatted while displayed (see amount machinery below).
const model = reactive({
  from: '',
  to: '',
  amount: null as number | null,
  date: new Date().toISOString().slice(0, 10),
  description: '',
  paymentModeId: 4,
})

// Names and placeholders wrap, so enlarged text stays readable on a phone
const WRAPPING_SELECT = {
  value: 'overflow-visible text-start whitespace-normal',
  placeholder: 'overflow-visible text-start whitespace-normal',
}

// Select options ---------------------------------------------------------------

interface SelectOption {
  value: string | number
  label: string
}

const fromOptions = computed<SelectOption[]>(() => {
  if (props.isAliasMode) {
    return props.aliases.map(alias => ({
      value: alias.id,
      label: alias.name,
    }))
  }
  return props.members.map(member => ({
    value: member.userId,
    label: [member.user.firstName, member.user.lastName].filter(Boolean).join(' '),
  }))
})

// Whose avatars stand next to the selected payer or recipient
const peopleOf = (id: string) => {
  if (props.isAliasMode) {
    const members = props.aliases.find(alias => alias.id === id)?.members ?? []
    return members.map(member => ({ ...member, id: member.id ?? '' }))
  }
  return props.members
    .filter(member => member.userId === id)
    .map(member => ({ ...member.user, id: member.userId }))
}

const labelOf = (id: string) => fromOptions.value.find(option => option.value === id)?.label ?? ''

const toOptions = computed<SelectOption[]>(() =>
  fromOptions.value.filter(option => option.value !== model.from),
)

const paymentModeOptions = computed<SelectOption[]>(() =>
  paymentModes.value.map(mode => ({
    value: mode.id,
    label: mode.name,
  })),
)

// Amount input handling ---------------------------------------------------------
// Same contract as ExpenseForm: comma and dot both act as the decimal separator,
// non-numeric characters are stripped, and the value is formatted to 2dp on
// blur so the formatter never fights typing while the field is focused.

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

const editingField = ref<string | null>(null) // id of the field currently being edited
const editingValue = ref<string>('') // raw string shown while editing

const displayValue = (id: string, numericVal: string | number | null | undefined): string =>
  editingField.value === id
    ? editingValue.value
    : (numericVal == null ? '' : formatAmount(numericVal))

const onAmountFocus = (id: string, numericVal: string | number | null | undefined): void => {
  editingField.value = id
  editingValue.value = numericVal == null ? '' : String(numericVal)
}

const onAmountInput = (raw: string): void => {
  editingValue.value = raw
  model.amount = parseAmount(raw)
}

const onAmountBlur = (): void => {
  editingField.value = null
  editingValue.value = ''
}

// Defaults + prefill ------------------------------------------------------------

onMounted(() => {
  // Defaults: from = the current user (or their alias); to stays empty — a
  // conscious choice so the recipient is always a deliberate pick.
  if (props.isAliasMode) {
    const userAlias = props.aliases.find(a => a.members?.some(m => m.id === props.currentUserId))
    if (userAlias) model.from = userAlias.id
  }
  else if (props.members.some(m => m.userId === props.currentUserId)) {
    model.from = props.currentUserId
  }

  // Prefill overrides defaults — unresolvable values are dropped silently.
  const pf = props.prefill
  if (pf?.from && !props.isAliasMode && fromOptions.value.some(o => o.value === pf.from)) {
    model.from = pf.from
  }
  if (pf?.fromAlias && props.isAliasMode && fromOptions.value.some(o => o.value === pf.fromAlias)) {
    model.from = pf.fromAlias
  }
  if (pf?.to && !props.isAliasMode && toOptions.value.some(o => o.value === pf.to)) {
    model.to = pf.to
  }
  if (pf?.toAlias && props.isAliasMode && toOptions.value.some(o => o.value === pf.toAlias)) {
    model.to = pf.toAlias
  }
  if (pf?.amount && pf.amount > 0) {
    model.amount = pf.amount
  }
})

// Validation ---------------------------------------------------------------------

interface ValidationError {
  name: string
  message: string
}

const validate = (): ValidationError[] => {
  const errors: ValidationError[] = []
  if (!model.from) {
    errors.push({ name: 'from', message: t('settle.fromRequired') })
  }
  else if (props.isAliasMode && !resolveAliasFromUserId()) {
    // Selected from-alias has no resolvable payer (no members).
    errors.push({ name: 'from', message: t('settle.fromRequired') })
  }
  if (!model.to) {
    errors.push({ name: 'to', message: t('settle.toRequired') })
  }
  if (model.from && model.to && model.from === model.to) {
    errors.push({ name: 'to', message: t('settle.cannotSettleSelf') })
  }
  if (!(model.amount !== null && model.amount > 0)) {
    errors.push({ name: 'amount', message: t('settle.amountRequired') })
  }
  if (!model.date) {
    errors.push({ name: 'date', message: t('settle.dateRequired') })
  }
  return errors
}

// Submit --------------------------------------------------------------------------

// Alias payer resolution is keyed off the SELECTED from-alias: the current user
// if they are a member, otherwise the alias's first member.
const resolveAliasFromUserId = (): string | null => {
  const alias = props.aliases.find(a => a.id === model.from)
  if (!alias) return null
  if (alias.members?.some(m => m.id === props.currentUserId)) return props.currentUserId
  return alias.members?.[0]?.id ?? null
}

const onSubmit = (): void => {
  if (props.isAliasMode) {
    const fromUserId = resolveAliasFromUserId()
    if (!fromUserId) return // No resolvable payer — the from field is already flagged by validate().

    emit('submit', {
      fromUserId,
      fromAliasId: model.from,
      toAliasId: model.to || null,
      amount: model.amount ?? 0,
      date: model.date,
      description: model.description || null,
      paymentModeId: model.paymentModeId,
    })
    return
  }

  emit('submit', {
    fromUserId: model.from,
    toUserId: model.to,
    amount: model.amount ?? 0,
    date: model.date,
    description: model.description || null,
    paymentModeId: model.paymentModeId,
  })
}
</script>
