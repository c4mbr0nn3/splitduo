<template>
  <UCard
    class="sd-surface sd-surface-hover"
    :ui="{ body: 'p-3 sm:p-4' }"
  >
    <NuxtLink
      :to="`/groups/${group.id}`"
      class="block"
    >
      <!-- Top row: title + actions -->
      <div class="flex items-start justify-between gap-2 sm:gap-3">
        <div class="min-w-0">
          <h3 class="font-semibold text-highlighted text-base sm:text-lg truncate">
            {{ group.name }}
          </h3>
          <p
            v-if="group.description"
            class="text-xs sm:text-sm text-muted truncate mt-0.5"
          >
            {{ group.description }}
          </p>
        </div>

        <span @click.stop>
          <UiButtonDropdown
            icon-only
            dropdown-icon="i-lucide-ellipsis-vertical"
            size="sm"
            square
            variant="ghost"
            color="neutral"
            :items="dropdownItems"
            :disabled="isDeleting || isArchiving"
          />
        </span>
      </div>

      <!-- Status badges -->
      <div class="flex flex-wrap items-center gap-2 mt-3">
        <UBadge
          v-if="isArchived"
          variant="soft"
          color="neutral"
          icon="i-lucide-archive"
          size="sm"
          :label="$t('groups.archivedBadge')"
        />

        <!-- The unsettled badge reflects the current user's net position, not a group-wide settlement check -->
        <UBadge
          v-if="isArchived && netBalance !== 0"
          variant="soft"
          color="warning"
          icon="i-lucide-alert-triangle"
          size="sm"
          :label="$t('groups.unsettledWarning')"
        />

        <UBadge
          v-if="group.memberCount"
          variant="soft"
          color="neutral"
          icon="i-lucide-users"
          size="sm"
          :label="t('groups.memberCount', { count: Number(group.memberCount) }, Number(group.memberCount))"
        />

        <UBadge
          v-if="group.useAliases && group.aliasSetupFinalized"
          variant="soft"
          color="info"
          icon="i-lucide-layers"
          size="sm"
          :label="$t('groups.alias')"
        />

        <UBadge
          v-if="group.useAliases && !group.aliasSetupFinalized"
          variant="soft"
          color="warning"
          icon="i-lucide-alert-triangle"
          size="sm"
          :label="$t('groups.aliasPending')"
        />
      </div>

      <!-- Bottom row: balance + updated -->
      <div class="flex items-end justify-between gap-2 mt-3 sm:mt-4">
        <div class="text-xs text-dimmed">
          {{ $t('common.updated') }} {{ formatDate(group.updatedAt) }}
        </div>

        <UBadge
          :color="balanceColor"
          variant="subtle"
          size="sm"
          class="font-semibold sd-tabular"
          :label="balanceLabel"
        />
      </div>
    </NuxtLink>
  </UCard>
</template>

<script setup lang="ts">
import type { Group } from '~/types/domain'
import { formatDate } from '~/utils/date'
import { formatCurrency } from '~/utils/currency'

const { t } = useI18n()

interface Props {
  group: Group
  isDeleting?: boolean
  isArchiving?: boolean
}
const props = withDefaults(defineProps<Props>(), {
  isDeleting: false,
  isArchiving: false,
})

const emit = defineEmits<{
  delete: [group: Group]
  archive: [group: Group]
  unarchive: [group: Group]
}>()

const navigateToEdit = () => {
  navigateTo(`/groups/${props.group.id}/edit/`)
}

const handleDelete = () => {
  emit('delete', props.group)
}

const handleArchive = () => {
  emit('archive', props.group)
}

const handleUnarchive = () => {
  emit('unarchive', props.group)
}

const isArchived = computed(() => props.group.status === 'archived')

const netBalance = computed(() => Number(props.group.netBalance))

// Archived groups only offer Unarchive + Delete (edit is meaningless while
// read-only); active groups keep Edit/Archive/Delete.
const dropdownItems = computed(() => {
  if (isArchived.value) {
    return [
      {
        label: t('groups.unarchive'),
        icon: 'i-lucide-archive-restore',
        onSelect: handleUnarchive,
      },
      {
        type: 'separator',
      },
      {
        label: t('groups.delete'),
        icon: 'i-lucide-trash-2',
        color: 'error',
        onSelect: handleDelete,
      },
    ]
  }
  return [
    {
      label: t('groups.edit'),
      icon: 'i-lucide-edit-2',
      color: 'info',
      onSelect: navigateToEdit,
    },
    {
      label: t('groups.archive'),
      icon: 'i-lucide-archive',
      onSelect: handleArchive,
    },
    {
      type: 'separator',
    },
    {
      label: t('groups.delete'),
      icon: 'i-lucide-trash-2',
      color: 'error',
      onSelect: handleDelete,
    },
  ]
})

const balanceColor = computed(() => {
  if (netBalance.value > 0) return 'success'
  if (netBalance.value < 0) return 'error'
  return 'neutral'
})

const balanceLabel = computed(() => {
  if (netBalance.value > 0) return t('groups.owed', { amount: formatCurrency(netBalance.value) })
  if (netBalance.value < 0) return t('groups.owes', { amount: formatCurrency(Math.abs(netBalance.value)) })
  return t('groups.settled')
})
</script>
