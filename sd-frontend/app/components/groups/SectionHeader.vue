<template>
  <div>
    <!-- Top-aligned so a name that wraps keeps the buttons on its first line -->
    <UiCardHeader
      :title="group?.name || $t('groups.groupDetails')"
      :size="isLongName ? 'md' : 'lg'"
      back-to="/groups"
    >
      <template #actions>
        <GroupsActionsDropdown
          class="shrink-0"
          :group="group"
          :is-exporting="isExporting"
          :is-deleting="isDeletingGroup"
          :is-archiving="isArchiving"
          @export="onExport"
          @delete="confirmDeleteGroup"
          @archive="onArchive"
          @unarchive="onUnarchive"
        />
      </template>
    </UiCardHeader>

    <p
      v-if="group?.description"
      class="mt-2 max-w-2xl text-sm text-toned wrap-break-word line-clamp-2"
    >
      {{ group.description }}
    </p>

    <nav
      v-if="group"
      class="mt-3 flex flex-wrap items-center gap-2"
    >
      <UButton
        v-if="group.memberCount"
        variant="soft"
        color="neutral"
        icon="i-lucide-users"
        size="sm"
        :label="t('groups.memberCount', { count: Number(group.memberCount) }, Number(group.memberCount))"
        :to="`/groups/${group.id}/members`"
      />

      <UButton
        variant="soft"
        color="neutral"
        icon="i-lucide-repeat"
        size="sm"
        :label="$t('recurring.title')"
        :to="`/groups/${group.id}/recurring`"
      />

      <template v-if="group.useAliases">
        <UButton
          v-if="group.aliasSetupFinalized && aliasCount !== null"
          variant="soft"
          color="neutral"
          icon="i-lucide-layers"
          size="sm"
          :label="$t('groups.aliasCount', { count: aliasCount }, aliasCount)"
          :to="`/groups/${group.id}/members`"
        />
        <UBadge
          v-else
          color="warning"
          variant="soft"
          icon="i-lucide-alert-triangle"
          :label="$t('groups.aliasPending')"
        />
      </template>
    </nav>
  </div>
</template>

<script setup lang="ts">
import type { Group } from '~/types/domain'

const { t } = useI18n()

interface Props {
  group?: Group | null
  aliasCount?: number | null
  isExporting?: boolean
  isArchiving?: boolean
}
const props = withDefaults(defineProps<Props>(), {
  group: null,
  aliasCount: null,
  isExporting: false,
  isArchiving: false,
})

const emit = defineEmits<{
  export: []
  archive: []
  unarchive: []
}>()

const { deleteGroup: deleteGroupAPI } = useGroups()
const modal = useModal()

const isDeletingGroup = ref(false)

// The large title fits about 15 characters per line on a phone, so a longer
// name steps down a size to stay within three lines.
const isLongName = computed(() => (props.group?.name?.length ?? 0) > 32)

const onExport = () => {
  emit('export')
}

// Archive/unarchive are owned by the parent detail page: it shows the
// confirmation and calls the composable, so this component only re-emits.
const onArchive = () => {
  emit('archive')
}

const onUnarchive = () => {
  emit('unarchive')
}

const confirmDeleteGroup = async () => {
  if (!props.group) return

  const confirmed = await modal.error({
    title: t('groups.deleteTitle'),
    subtitle: t('groups.deleteConfirm'),
    content: t('groups.deleteContent', { name: props.group.name }),
    confirmText: t('groups.deleteButton'),
    cancelText: t('common.cancel'),
  })

  if (confirmed) {
    await deleteGroup()
  }
}

const deleteGroup = async () => {
  isDeletingGroup.value = true
  try {
    await deleteGroupAPI(props.group!.id)
    await navigateTo('/groups')
  }
  catch (error) {
    console.error('Failed to delete group:', error)
  }
  finally {
    isDeletingGroup.value = false
  }
}
</script>
