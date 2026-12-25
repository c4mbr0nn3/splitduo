<template>
  <div class="py-6 sm:py-8">
    <UiCardHeader
      size="lg"
      :title="$t('groups.title')"
      :subtitle="$t('groups.subtitle')"
      class="mb-6"
    />

    <!-- Search Controls -->
    <div class="flex items-center gap-3 mb-6 w-full">
      <UInput
        v-model="searchInput"
        icon="i-lucide-search"
        :placeholder="$t('groups.search')"
        class="w-full sm:w-64 md:w-80"
      />
      <UButton
        icon="i-lucide-refresh-cw"
        variant="ghost"
        :loading="isLoadingGroups"
        @click="refreshGroups"
      />
      <UButton
        to="/groups/add"
        icon="i-lucide-plus"
        square
        class="sm:hidden"
      />
      <UButton
        to="/groups/add"
        icon="i-lucide-plus"
        :label="$t('groups.newGroup')"
        class="hidden sm:inline-flex"
      />
    </div>

    <!-- Active / Archived toggle (drives ?status=; refreshes via watch below) -->
    <UTabs
      v-model="statusTab"
      :content="false"
      :items="statusTabs"
      class="mb-6"
    />

    <!-- Loading State -->
    <div
      v-if="showSkeleton"
      class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-3 sm:gap-4 lg:gap-6"
    >
      <GroupsGroupCardSkeleton
        v-for="i in 6"
        :key="i"
      />
    </div>

    <!-- Empty State -->
    <UiEmptyState
      v-else-if="filteredGroups.length === 0"
      :icon="isArchivedStatus ? 'i-lucide-archive' : 'i-lucide-users'"
      :title="emptyTitle"
      :subtitle="emptySubtitle"
    >
      <template #action>
        <!-- Creating a group always lands in the active tab, so the action is meaningless here -->
        <UButton
          v-if="!isArchivedStatus"
          :label="$t('dashboard.createFirstGroup')"
          icon="i-lucide-plus"
          @click="createNewGroup"
        />
      </template>
    </UiEmptyState>

    <!-- Groups Grid -->
    <div
      v-else
      class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-3 sm:gap-4 lg:gap-6"
    >
      <GroupsGroupCard
        v-for="group in filteredGroups"
        :key="group.id"
        :group="group"
        :is-deleting="isDeletingGroup"
        :is-archiving="isArchivingGroup"
        @delete="confirmDeleteGroup"
        @archive="confirmArchiveGroup"
        @unarchive="handleUnarchiveGroup"
      />
    </div>
  </div>
</template>

<script setup lang="ts">
import type { Group } from '~/types/domain'

const { t } = useI18n()

const { groups, fetchGroups, isLoading: isLoadingGroups, deleteGroup: deleteGroupAPI, archiveGroup: archiveGroupAPI, unarchiveGroup: unarchiveGroupAPI } = useGroups()

const route = useRoute()
const router = useRouter()

const showSkeleton = ref(true)
const modal = useModal()

// Search functionality
const { searchInput, debouncedSearchQuery } = useDebounceSearch()

// Delete group state
const isDeletingGroup = ref(false)

// Archive/unarchive state — disables every kebab while a toggle is in flight
const isArchivingGroup = ref(false)

// --- Active/Archived tabs ---
// The tab lives in the URL (?status=) so back/forward lands on the right list;
// default is active. The backend already excludes archived groups by default.
const isArchivedStatus = computed(() => route.query.status === 'archived')

const statusTabs = computed(() => [
  { label: t('groups.tabs.active'), icon: 'i-lucide-users', value: 'active' },
  { label: t('groups.tabs.archived'), icon: 'i-lucide-archive', value: 'archived' },
])

const statusTab = computed({
  get: () => isArchivedStatus.value ? 'archived' : 'active',
  set: (status: string) => {
    // Spread the existing query so this stays additive if the page gains params later
    router.push({ query: { ...route.query, status } })
  },
})

// Refetch on tab change (including browser back/forward) so the list always
// matches the query param.
watch(() => route.query.status, () => {
  void refreshGroups()
})

// Computed
const filteredGroups = computed(() => {
  if (!debouncedSearchQuery.value) return groups.value

  const query = debouncedSearchQuery.value.toLowerCase()
  return groups.value.filter((group) => {
    return (
      group.name.toLowerCase().includes(query)
      || (group.description && group.description.toLowerCase().includes(query))
    )
  })
})

const emptyTitle = computed(() => {
  if (debouncedSearchQuery.value) return t('groups.notFound')
  return isArchivedStatus.value ? t('groups.emptyArchived') : t('groups.noGroupsYet')
})

const emptySubtitle = computed(() => {
  if (debouncedSearchQuery.value) return t('groups.noMatch')
  return isArchivedStatus.value ? t('groups.emptyArchivedHint') : t('groups.createFirst')
})

// Refresh groups (status read from the route so tabs and back/forward agree)
const refreshGroups = async () => {
  try {
    await fetchGroups(isArchivedStatus.value ? { status: 'archived' } : {})
  }
  catch (error: unknown) {
    console.error('Failed to refresh groups:', error)
  }
}

// Fetch groups on component mount
onMounted(async () => {
  try {
    await withMinDuration(() => refreshGroups())
  }
  finally {
    showSkeleton.value = false
  }
})

// Navigation handlers
const createNewGroup = () => {
  navigateTo('/groups/add')
}

// Delete group handlers
const confirmDeleteGroup = async (group: Group) => {
  const confirmed = await modal.error({
    title: t('groups.deleteTitle'),
    subtitle: t('groups.deleteConfirm'),
    content: t('groups.deleteContent', { name: group.name }),
    confirmText: t('groups.deleteButton'),
    cancelText: t('common.cancel'),
  })

  if (confirmed) {
    await deleteGroup(group.id)
  }
}

const deleteGroup = async (groupId: string) => {
  isDeletingGroup.value = true
  try {
    await deleteGroupAPI(groupId)
  }
  catch (error: unknown) {
    console.error('Failed to delete group:', error)
  }
  finally {
    isDeletingGroup.value = false
  }
}

// Archive/unarchive handlers
const confirmArchiveGroup = async (group: Group) => {
  const netBalance = Number(group.netBalance)
  // Archive is reversible — a plain confirm dialog, not the error-styled one
  const confirmed = await modal.confirm({
    title: t('groups.archiveTitle'),
    subtitle: t('groups.archiveConfirm'),
    content: netBalance !== 0
      ? `${t('groups.archiveContent', { name: group.name })} ${t('groups.unsettledWarning')}`
      : t('groups.archiveContent', { name: group.name }),
    confirmText: t('groups.archive'),
    cancelText: t('common.cancel'),
  })

  if (confirmed) {
    await toggleArchive(group.id, archiveGroupAPI)
  }
}

// Unarchive is low-risk and reversible, so it goes without a confirmation
const handleUnarchiveGroup = async (group: Group) => {
  await toggleArchive(group.id, unarchiveGroupAPI)
}

const toggleArchive = async (
  groupId: string,
  toggle: (id: string) => Promise<unknown>,
) => {
  isArchivingGroup.value = true
  try {
    await toggle(groupId)
    // Refetch via refreshGroups(), not the composable's local replacement: the
    // toggle response DTO carries netBalance = 0 and the group also moves tabs
    // server-side, so a plain refetch of the route's status is the safe sync.
    await refreshGroups()
  }
  catch {
    // Error shown via toast
  }
  finally {
    isArchivingGroup.value = false
  }
}

// Page meta
useHead({
  title: computed(() => t('groups.title')),
})

definePageMeta({
  middleware: 'auth',
})
</script>
