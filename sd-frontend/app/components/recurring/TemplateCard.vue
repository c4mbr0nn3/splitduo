<template>
  <!-- The bases are in rem, so with enlarged text the controls drop below the text instead of squeezing it -->
  <div class="flex flex-wrap items-center justify-end gap-x-1 pe-2 sm:flex-nowrap sm:gap-x-3 sm:pe-3">
    <component
      :is="readOnly ? 'div' : NuxtLink"
      v-bind="readOnly ? {} : { to: `/groups/${template.groupId}/recurring/${template.id}/edit` }"
      class="min-h-16 min-w-0 flex-[1_1_13rem] rounded-2xl py-3 ps-4 pe-2 transition-colors sm:ps-6"
      :class="readOnly ? '' : 'hover:bg-muted focus-visible:-outline-offset-2'"
    >
      <!-- The basis is in rem, so with enlarged text the amount drops below the title instead of breaking its words -->
      <div class="flex flex-wrap items-baseline gap-x-3">
        <div class="flex min-w-0 flex-[1_1_8rem] flex-wrap items-center gap-x-2 gap-y-1">
          <h3 class="max-w-full text-base leading-6 font-medium text-highlighted wrap-break-word">
            {{ template.title }}
          </h3>
          <UBadge
            v-for="badge in badges"
            :key="badge.label"
            :color="badge.color"
            variant="soft"
            size="sm"
            :label="badge.label"
          />
        </div>
        <span class="shrink-0 text-base leading-6 font-semibold tabular-nums text-highlighted">
          {{ formatCurrency(template.amount) }}
        </span>
      </div>
      <!-- One line from sm up; on a phone each part stays whole and wraps when it has to -->
      <p class="mt-0.5 flex flex-wrap gap-x-3 text-sm text-toned">
        <span>{{ summaryText }}</span>
        <span v-if="showsNext">{{ $t('recurring.next') }} {{ nextOccurrenceText }}</span>
        <span v-if="payerLabel">{{ payerLabel }}</span>
      </p>
      <p
        v-if="!template.isActive && template.pausedReason"
        class="mt-1 text-sm text-warning wrap-break-word"
      >
        {{ template.pausedReason }}
      </p>
    </component>
    <USwitch
      v-if="!readOnly"
      :model-value="template.isActive"
      :aria-label="`${$t('recurring.activeLabel')}: ${template.title}`"
      @update:model-value="value => emit('toggle', value)"
    />
    <UiButtonDropdown
      v-if="!readOnly"
      class="shrink-0"
      icon-only
      dropdown-icon="i-lucide-ellipsis-vertical"
      :menu-label="`${$t('common.actions')}: ${template.title}`"
      size="sm"
      variant="ghost"
      color="neutral"
      :items="dropdownItems"
    />
  </div>
</template>

<script setup lang="ts">
import type { DeepReadonly } from 'vue'
// Imported because Nuxt resolves component names at build time, and it does not
// rewrite a resolveComponent() call made inside a template expression.
import { NuxtLink } from '#components'
import type { RecurringExpenseTemplate } from '~/types/domain'

const props = defineProps<{
  template: DeepReadonly<RecurringExpenseTemplate>
  readOnly?: boolean
  /** Whose money it takes, e.g. "Alice pays"; left out when unknown */
  payerLabel?: string
}>()

const emit = defineEmits<{
  toggle: [isActive: boolean]
  edit: []
  delete: []
}>()

const { t } = useI18n()
const modal = useModal()

const summaryText = computed(() =>
  props.template.summary || t('recurring.noScheduleSummary'))

const nextOccurrenceText = computed(() =>
  props.template.nextOccurrence
    ? formatDateString(props.template.nextOccurrence)
    : t('recurring.noNextOccurrence'))

// The API leaves the next date out for a paused template, and for an active one
// whose end date leaves nothing more to come.
const hasEnded = computed(() =>
  props.template.isActive && !props.template.nextOccurrence && !!props.template.endDate)

// "Paused" and "Ended" already say that no date is coming
const showsNext = computed(() => props.template.isActive && !hasEnded.value)

interface StatusBadge {
  color: 'warning' | 'neutral'
  label: string
}

const badges = computed<StatusBadge[]>(() => {
  const { isActive, pausedReason } = props.template
  const pending = Number(props.template.pendingCount) || 0
  const missed = Number(props.template.missedCount) || 0
  const skipped = props.template.skippedPeriodDates?.length ?? 0

  const list: StatusBadge[] = []
  // A reason means the app paused it because something is wrong, not a member by choice
  if (!isActive) list.push({ color: pausedReason ? 'warning' : 'neutral', label: t('recurring.pausedBadge') })
  if (hasEnded.value) list.push({ color: 'neutral', label: t('recurring.endedBadge') })
  if (pending) list.push({ color: 'warning', label: t('recurring.pendingBadge', { count: pending }, pending) })
  if (missed) list.push({ color: 'warning', label: t('recurring.missedBadge', { count: missed }, missed) })
  else if (skipped) list.push({ color: 'neutral', label: t('recurring.skippedBadge', { count: skipped }, skipped) })
  return list
})

const dropdownItems = computed(() => [
  {
    label: t('expenses.edit'),
    icon: 'i-lucide-edit-2',
    onSelect: () => emit('edit'),
  },
  { type: 'separator' },
  {
    label: t('expenses.delete'),
    icon: 'i-lucide-trash-2',
    color: 'error' as const,
    onSelect: confirmDelete,
  },
])

const confirmDelete = async (): Promise<void> => {
  const confirmed = await modal.error({
    title: t('recurring.deleteTitle'),
    subtitle: t('recurring.deleteConfirm'),
    content: t('recurring.deleteContent', { title: props.template.title }),
    confirmText: t('recurring.deleteButton'),
    cancelText: t('common.cancel'),
  })

  if (confirmed) {
    emit('delete')
  }
}
</script>
