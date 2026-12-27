<template>
  <UInputDate
    ref="inputDate"
    :model-value="calendarValue"
    :size="size"
    :disabled="disabled"
    :role="label ? 'group' : undefined"
    :aria-label="label"
    class="w-full"
    :ui="{ base: 'flex-wrap pe-12' }"
    @update:model-value="calendarValue = ($event as typeof calendarValue)"
  >
    <template #trailing>
      <UPopover :reference="inputDate?.inputsRef?.[3]?.$el">
        <UButton
          icon="i-lucide-calendar"
          color="neutral"
          variant="ghost"
          size="xs"
          :aria-label="label ? `${label}: ${$t('common.selectDate')}` : $t('common.selectDate')"
          :disabled="disabled"
        />
        <template #content>
          <UCalendar
            v-model="calendarValue"
            class="p-2"
          />
        </template>
      </UPopover>
    </template>
  </UInputDate>
</template>

<script setup lang="ts">
import { parseDate } from '@internationalized/date'

interface Props {
  size?: 'xs' | 'sm' | 'md' | 'lg' | 'xl'
  disabled?: boolean
  /** Name of the field for assistive technology, which otherwise hears only month, day, year */
  label?: string
}
withDefaults(defineProps<Props>(), {
  size: 'md',
  label: undefined,
})

const modelValue = defineModel<string | null>({ default: null })

const inputDate = useTemplateRef('inputDate')

const calendarValue = computed({
  get: () => {
    if (!modelValue.value) return undefined
    try {
      return parseDate(modelValue.value)
    }
    catch {
      return undefined
    }
  },
  set: (val) => { modelValue.value = val ? val.toString() : null },
})
</script>
