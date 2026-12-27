<template>
  <UCard>
    <h3 class="mb-4 hidden font-display text-xl font-semibold text-highlighted md:block">
      {{ $t('expenses.filterTitle') }}
    </h3>
    <div class="space-y-4">
      <UFormField :label="$t('expenses.filterSearch')">
        <UInput
          v-model="filters.search"
          :placeholder="$t('expenses.filterSearchPlaceholder')"
          class="w-full"
        />
      </UFormField>
      <UFormField :label="$t('expenses.filterFrom')">
        <UiInputDate
          v-model="filters.startDate"
          :label="$t('expenses.filterFrom')"
          size="xl"
        />
      </UFormField>
      <UFormField :label="$t('expenses.filterTo')">
        <UiInputDate
          v-model="filters.endDate"
          :label="$t('expenses.filterTo')"
          size="xl"
        />
      </UFormField>
      <UFormField :label="$t('expenses.filterCategory')">
        <USelect
          v-model="filters.category"
          :items="categoryOptions"
          :placeholder="anyOptionLabel(categoryOptions)"
          class="w-full"
        />
      </UFormField>
      <UFormField :label="$t('expenses.filterPaidBy')">
        <USelect
          v-model="paidById"
          :items="memberOptions"
          :placeholder="anyOptionLabel(memberOptions)"
          class="w-full"
        />
      </UFormField>
      <div class="grid grid-cols-2 gap-2 pt-1">
        <UButton
          :label="$t('expenses.filterClear')"
          variant="ghost"
          color="neutral"
          block
          :disabled="activeFilterCount === 0"
          @click="$emit('clear')"
        />
        <UButton
          :label="$t('expenses.filterApply')"
          variant="soft"
          color="neutral"
          block
          :disabled="pendingFilterCount === 0"
          @click="$emit('apply')"
        />
      </div>
    </div>
  </UCard>
</template>

<script setup lang="ts">
interface ExpenseFilters {
  search?: string
  startDate?: string
  endDate?: string
  category?: string
  userId?: string
  aliasId?: string
}

interface SelectOption {
  value: string | null
  label: string
}

const filters = defineModel<ExpenseFilters>('filters', { required: true })

interface Props {
  categoryOptions: SelectOption[]
  memberOptions: SelectOption[]
  activeFilterCount?: number
  memberField?: 'userId' | 'aliasId'
}
const props = withDefaults(defineProps<Props>(), {
  memberField: 'userId',
})

defineEmits<{
  apply: []
  clear: []
}>()

const pendingFilterCount = computed(() =>
  Object.values(filters.value).filter(Boolean).length,
)

// An untouched filter is undefined, not null, so its select would look blank
const anyOptionLabel = (options: SelectOption[]) =>
  options.find(option => option.value === null)?.label

const paidById = computed({
  get: () => filters.value[props.memberField],
  set: (value: string | undefined) => {
    filters.value[props.memberField] = value
  },
})
</script>
