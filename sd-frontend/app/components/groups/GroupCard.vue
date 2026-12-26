<template>
  <!-- The menu sits beside the link, not inside it: a button nested in a link is unusable by keyboard -->
  <div class="flex items-start pe-2 transition-colors hover:bg-muted sm:pe-3">
    <NuxtLink
      :to="`/groups/${group.id}`"
      class="flex min-h-16 min-w-0 flex-1 flex-wrap items-start justify-end gap-x-4 gap-y-1 rounded-2xl py-4 ps-4 pe-2 focus-visible:-outline-offset-2 sm:ps-6"
    >
      <!-- The basis is in rem, so with enlarged text the balance drops below the name instead of squeezing it out -->
      <div class="min-w-0 flex-[1_1_9rem]">
        <h2 class="font-semibold text-highlighted wrap-break-word">
          {{ group.name }}
        </h2>
        <p
          v-if="group.description"
          class="mt-0.5 truncate text-sm text-toned"
        >
          {{ group.description }}
        </p>

        <p class="mt-0.5 flex flex-wrap items-center gap-x-1.5 text-sm text-muted">
          <template v-if="group.memberCount">
            <span>{{ t('groups.memberCount', { count: Number(group.memberCount) }, Number(group.memberCount)) }}</span>
            <span aria-hidden="true">·</span>
          </template>
          <span>
            <!-- No room for the word on a phone, but screen readers still get it -->
            <span class="sr-only sm:not-sr-only">{{ $t('common.updated') }}</span>
            {{ formatDate(group.updatedAt) }}
          </span>
        </p>

        <div
          v-if="isArchived || (group.useAliases && group.aliasSetupFinalized)"
          class="mt-2 flex flex-wrap gap-2"
        >
          <UBadge
            v-if="isArchived"
            variant="soft"
            color="neutral"
            icon="i-lucide-archive"
            size="sm"
            :label="$t('groups.archivedBadge')"
          />
          <UBadge
            v-if="group.useAliases && group.aliasSetupFinalized"
            variant="soft"
            color="neutral"
            icon="i-lucide-layers"
            size="sm"
            :label="$t('groups.alias')"
          />
        </div>

        <!-- Text rather than badges: these sentences need to wrap -->
        <p
          v-for="warning in warnings"
          :key="warning"
          class="mt-1 flex items-start gap-1.5 text-sm text-warning"
        >
          <UIcon
            name="i-lucide-alert-triangle"
            class="mt-0.5 size-4 shrink-0"
          />
          {{ warning }}
        </p>
      </div>

      <DashboardGroupBalance :net-balance="group.netBalance" />
    </NuxtLink>

    <UiButtonDropdown
      class="mt-2.5 shrink-0"
      icon-only
      dropdown-icon="i-lucide-ellipsis-vertical"
      :menu-label="`${$t('common.actions')}: ${group.name}`"
      size="sm"
      variant="ghost"
      color="neutral"
      :items="dropdownItems"
      :disabled="isDeleting || isArchiving"
    />
  </div>
</template>

<script setup lang="ts">
import type { Group } from '~/types/domain'
import { formatDate } from '~/utils/date'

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

// Rounded first, so half a cent left over by a split still reads as settled
const isSettled = computed(() => Math.round(Number(props.group.netBalance) * 100) === 0)

const warnings = computed(() => {
  const messages: string[] = []
  // Reflects the current user's net position, not a group-wide settlement check
  if (isArchived.value && !isSettled.value) messages.push(t('groups.unsettledWarning'))
  if (props.group.useAliases && !props.group.aliasSetupFinalized) messages.push(t('groups.aliasPending'))
  return messages
})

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
</script>
