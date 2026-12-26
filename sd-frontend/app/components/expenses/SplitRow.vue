<template>
  <!-- The bases are in rem, so with enlarged text the share drops below the name instead of squeezing it -->
  <li class="flex min-h-14 flex-wrap items-center justify-end gap-x-3 gap-y-2 py-2">
    <!-- Someone who left the group cannot be included or excluded any more -->
    <ExpensesSplitPerson
      v-if="departed"
      v-bind="person"
      muted
      class="flex-[1_1_9rem]"
    />
    <UCheckbox
      v-else
      :model-value="included"
      color="neutral"
      indicator="end"
      size="xl"
      class="min-w-0 flex-[1_1_9rem] items-center"
      :aria-label="person.name"
      :ui="{ wrapper: 'min-w-0 me-3', label: 'cursor-pointer' }"
      @update:model-value="value => emit('toggle', value === true)"
    >
      <template #label>
        <ExpensesSplitPerson
          v-bind="person"
          :muted="!included"
        />
      </template>
    </UCheckbox>

    <UInput
      :model-value="value"
      type="text"
      inputmode="decimal"
      size="lg"
      class="w-32 max-w-full shrink-0"
      :ui="{ base: ['text-end tabular-nums', percentage ? 'ps-3 pe-8' : 'ps-6 pe-3'], leading: 'ps-2.5', trailing: 'pe-3' }"
      :placeholder="percentage ? '%' : undefined"
      :disabled="departed || !included || inputDisabled"
      :aria-label="`${person.name}: ${percentage ? $t('expenses.splitByPercentage') : $t('expenses.amount')}`"
      :aria-describedby="describedBy"
      :aria-invalid="invalid || undefined"
      @focus="emit('focus')"
      @update:model-value="raw => emit('input', raw)"
      @blur="emit('blur')"
    >
      <template
        v-if="!percentage"
        #leading
      >
        <span
          class="text-muted"
          aria-hidden="true"
        >€</span>
      </template>
      <template
        v-if="percentage && value"
        #trailing
      >
        <span
          class="text-muted"
          aria-hidden="true"
        >%</span>
      </template>
    </UInput>
  </li>
</template>

<script setup lang="ts">
import type { SplitPersonInfo } from './SplitPerson.vue'

interface Props {
  person: {
    name: string
    people: SplitPersonInfo[]
    isCurrentUser?: boolean
    detail?: string
    warning?: string
  }
  /** The share as shown in its field, already formatted by the form */
  value: string
  included?: boolean
  percentage?: boolean
  inputDisabled?: boolean
  /** Has a saved share but is no longer in the group: shown, never edited */
  departed?: boolean
  /** Id of the message about the whole split */
  describedBy?: string
  /** Saving was refused because of the split */
  invalid?: boolean
}
defineProps<Props>()

const emit = defineEmits<{
  toggle: [included: boolean]
  focus: []
  input: [raw: string]
  blur: []
}>()
</script>
