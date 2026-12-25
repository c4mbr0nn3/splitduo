<template>
  <UInputDate
    ref="inputDate"
    :model-value="calendarValue"
    :size="size"
    :disabled="disabled"
    class="w-full"
    @update:model-value="calendarValue = ($event as typeof calendarValue)"
  >
    <template #trailing>
      <UPopover :reference="inputDate?.inputsRef?.[3]?.$el">
        <UButton
          icon="i-lucide-calendar"
          color="neutral"
          variant="ghost"
          size="xs"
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
}
withDefaults(defineProps<Props>(), {
  size: 'md',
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
