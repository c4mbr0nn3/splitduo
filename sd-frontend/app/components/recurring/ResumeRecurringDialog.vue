<template>
  <UModal
    v-model:open="isOpen"
    :dismissible="!isSubmitting"
    :content="dialogLabels"
  >
    <template #header>
      <div class="min-w-0">
        <h2
          :id="titleId"
          class="font-display text-xl font-semibold text-highlighted text-balance"
        >
          {{ $t('recurring.resume.missedTitle', { count: missedCount }, missedCount) }}
        </h2>
        <p class="mt-1 text-sm text-muted wrap-break-word">
          {{ template.title }}
        </p>
      </div>
    </template>

    <template #body>
      <div class="space-y-3">
        <p
          :id="descriptionId"
          class="text-base text-default"
        >
          {{ $t('recurring.resume.missedContent', { count: missedCount }, missedCount) }}
        </p>
        <ul
          v-if="missedDates.length"
          class="divide-y divide-default text-sm text-toned tabular-nums"
        >
          <li
            v-for="date in missedDates"
            :key="date"
            class="py-2"
          >
            {{ formatDateString(date) }}
          </li>
        </ul>
      </div>

      <!-- In the body, so that with enlarged text the buttons scroll away instead of covering the dates.
           On phones they stack, with the main one on top. -->
      <div class="mt-6 flex w-full flex-col-reverse gap-2 sm:flex-row sm:flex-wrap sm:justify-end">
        <UButton
          color="neutral"
          variant="ghost"
          :disabled="isSubmitting"
          class="justify-center"
          @click="close"
        >
          {{ $t('recurring.resume.cancel') }}
        </UButton>
        <UButton
          color="neutral"
          variant="outline"
          :disabled="isSubmitting"
          class="justify-center"
          @click="resume('backfill')"
        >
          {{ $t('recurring.resume.backfillButton') }}
        </UButton>
        <UButton
          :loading="isSubmitting"
          :disabled="isSubmitting"
          class="justify-center"
          @click="resume('skip')"
        >
          {{ $t('recurring.resume.skipButton') }}
        </UButton>
      </div>
    </template>
  </UModal>
</template>

<script setup lang="ts">
import type { DeepReadonly } from 'vue'
import type { ModalProps } from '@nuxt/ui'
import type { RecurringExpenseTemplate, ResumeStrategy } from '~/types/domain'

const props = defineProps<{
  template: DeepReadonly<RecurringExpenseTemplate>
}>()

const emit = defineEmits<{
  resume: [strategy: ResumeStrategy]
  cancel: []
}>()

const isOpen = defineModel<boolean>('open', { default: true })

const isSubmitting = ref(false)

// A custom header does not name the dialog for screen readers, so it is linked by id
const titleId = useId()
const descriptionId = useId()
// The modal passes these on to its element, but its types only list its own options
const dialogLabels = { 'aria-labelledby': titleId, 'aria-describedby': descriptionId } as ModalProps['content']

const missedCount = computed(() => Number(props.template.missedCount) || 0)

const missedDates = computed(() => props.template.skippedPeriodDates ?? [])

const resume = (strategy: ResumeStrategy): void => {
  emit('resume', strategy)
}

// Explicit cancel button: closing the modal triggers the watch below,
// which emits cancel and leaves the template paused.
const close = (): void => {
  isOpen.value = false
}

const onCancel = (): void => {
  emit('cancel')
}

// Closing via the overlay/ESC (dismissible) leaves the template paused
watch(isOpen, (open) => {
  if (!open) onCancel()
})
</script>
