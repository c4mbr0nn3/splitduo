<template>
  <UiButtonDropdown
    :items="dropdownItems"
    icon-only
    dropdown-icon="i-lucide-ellipsis-vertical"
    size="sm"
    variant="outline"
    color="neutral"
  />
</template>

<script setup lang="ts">
import type { Group } from '~/types/domain'

const { t } = useI18n()

interface Props {
  group?: Group | null
  isExporting?: boolean
  isDeleting?: boolean
  isArchiving?: boolean
}
const props = withDefaults(defineProps<Props>(), {
  group: null,
  isExporting: false,
  isDeleting: false,
  isArchiving: false,
})

const emit = defineEmits<{
  export: []
  delete: []
  archive: []
  unarchive: []
}>()

const isArchived = computed(() => props.group?.status === 'archived')

const navigateToEdit = () => {
  if (!props.group?.id) return
  navigateTo(`/groups/${props.group.id}/edit/`)
}

const navigateToImports = () => {
  if (!props.group?.id) return
  navigateTo(`/groups/${props.group.id}/imports`)
}

const navigateToInvite = () => {
  if (!props.group?.id) return
  navigateTo(`/groups/${props.group.id}/invite`)
}

const handleExport = () => {
  emit('export')
}

const handleDelete = () => {
  emit('delete')
}

const handleArchive = () => {
  emit('archive')
}

const handleUnarchive = () => {
  emit('unarchive')
}

// Archived groups disable Invite/Edit (read-only) but keep Import, whose page is
// then a read-only history. They offer Unarchive in place of Archive and keep
// Delete Group available; archive/unarchive actions are
// disabled while a toggle is in flight.
const dropdownItems = computed(() => [
  {
    label: t('groups.inviteUsers'),
    icon: 'i-lucide-user-plus',
    onSelect: navigateToInvite,
    disabled: isArchived.value,
  },
  {
    label: t('groups.importFile'),
    icon: 'i-lucide-upload',
    onSelect: navigateToImports,
  },
  {
    label: t('groups.exportToCsv'),
    icon: 'i-lucide-download',
    onSelect: handleExport,
    disabled: props.isExporting,
  },
  {
    type: 'separator',
  },
  {
    label: t('groups.editGroup'),
    icon: 'i-lucide-edit-2',
    color: 'info',
    onSelect: navigateToEdit,
    disabled: isArchived.value,
  },
  isArchived.value
    ? {
        label: t('groups.unarchive'),
        icon: 'i-lucide-archive-restore',
        onSelect: handleUnarchive,
        disabled: props.isArchiving,
      }
    : {
        label: t('groups.archive'),
        icon: 'i-lucide-archive',
        onSelect: handleArchive,
        disabled: props.isArchiving,
      },
  {
    type: 'separator',
  },
  {
    label: t('groups.deleteGroup'),
    icon: 'i-lucide-trash-2',
    color: 'error',
    disabled: props.isDeleting,
    onSelect: handleDelete,
  },
])
</script>
