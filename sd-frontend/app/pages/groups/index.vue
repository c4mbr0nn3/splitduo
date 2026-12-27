<template>
  <div class="py-6 sm:py-8">
    <UiCardHeader
      size="lg"
      :title="$t('groups.title')"
      :subtitle="$t('groups.subtitle')"
      class="mb-6"
    >
      <!-- With no groups at all, the empty state below offers the same action -->
      <template
        v-if="!hasNoGroups"
        #actions
      >
        <UButton
          to="/groups/add"
          icon="i-lucide-plus"
          square
          class="shrink-0 sm:hidden"
          :aria-label="$t('groups.newGroup')"
        />
        <UButton
          to="/groups/add"
          icon="i-lucide-plus"
          :label="$t('groups.newGroup')"
          class="hidden shrink-0 sm:inline-flex"
        />
      </template>
    </UiCardHeader>

    <div class="mb-4 flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
      <!-- Active / Archived toggle (drives ?status=; refreshes via watch below) -->
      <UTabs
        v-model="statusTab"
        :content="false"
        :items="statusTabs"
        class="w-full sm:w-80"
      />

      <div class="flex items-center gap-2">
        <UInput
          v-model="searchInput"
          icon="i-lucide-search"
          :placeholder="$t('groups.search')"
          :aria-label="$t('groups.search')"
          class="w-full sm:w-64 md:w-80"
        />
        <UButton
          icon="i-lucide-refresh-cw"
          color="neutral"
          variant="ghost"
          square
          :aria-label="$t('common.refresh')"
          :loading="isLoadingGroups"
          @click="refreshGroups"
        />
      </div>
    </div>

    <!-- Rows run edge to edge, so the panel has no padding of its own -->
    <UCard
      v-if="isListPending || filteredGroups.length > 0"
      :ui="{ body: 'p-0 sm:p-0' }"
    >
      <p
        v-if="isListPending"
        class="sr-only"
        role="status"
      >
        {{ $t('common.loading') }}
      </p>
      <div
        v-if="isListPending"
        class="divide-y divide-default"
      >
        <GroupsGroupCardSkeleton
          v-for="i in 6"
          :key="i"
        />
      </div>
      <ul
        v-else
        class="divide-y divide-default"
      >
        <li
          v-for="group in filteredGroups"
          :key="group.id"
        >
          <GroupsGroupCard
            :group="group"
            :is-deleting="isDeletingGroup"
            :is-archiving="isArchivingGroup"
            @delete="confirmDeleteGroup"
            @archive="confirmArchiveGroup"
            @unarchive="handleUnarchiveGroup"
          />
        </li>
      </ul>
    </UCard>

    <UiEmptyState
      v-else-if="loadFailed"
      icon="i-lucide-users"
      :title="$t('dashboard.recurringFailed')"
    >
      <template #action>
        <UButton
          color="neutral"
          variant="soft"
          :label="$t('common.retry')"
          @click="retryLoad"
        />
      </template>
    </UiEmptyState>

    <UiEmptyState
      v-else
      :icon="isArchivedStatus ? 'i-lucide-archive' : 'i-lucide-users'"
      :title="emptyTitle"
      :subtitle="emptySubtitle"
    >
      <template
        v-if="hasNoGroups"
        #action
      >
        <UButton
          :label="$t('dashboard.createFirstGroup')"
          icon="i-lucide-plus"
          @click="createNewGroup"
        />
      </template>
    </UiEmptyState>
  </div>
</template>

<script setup lang="ts">
import type { Group } from '~/types/domain'

const { t } = useI18n()

const { groups, fetchGroups, isLoading: isLoadingGroups, deleteGroup: deleteGroupAPI, archiveGroup: archiveGroupAPI, unarchiveGroup: unarchiveGroupAPI } = useGroups()

const route = useRoute()
const router = useRouter()

const showSkeleton = ref(true)
// After a failed load an empty list does not mean the user has no groups
const loadFailed = ref(false)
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

// Until the other tab's request succeeds, `groups` still holds the previous tab's
// list. Showing it under the new tab would call active groups archived.
const tabGroups = computed(() =>
  groups.value.filter(group => (group.status === 'archived') === isArchivedStatus.value))

const filteredGroups = computed(() => {
  if (!debouncedSearchQuery.value) return tabGroups.value

  const query = debouncedSearchQuery.value.toLowerCase()
  return tabGroups.value.filter((group) => {
    return (
      group.name.toLowerCase().includes(query)
      || (group.description && group.description.toLowerCase().includes(query))
    )
  })
})

// An empty list says nothing about the user's groups until its request is done
const isListPending = computed(() =>
  showSkeleton.value || (isLoadingGroups.value && tabGroups.value.length === 0))

// Only the active tab can tell: creating a group always lands there
const hasNoGroups = computed(() =>
  !isListPending.value && !loadFailed.value && !isArchivedStatus.value && tabGroups.value.length === 0)

const emptyTitle = computed(() => {
  if (debouncedSearchQuery.value && tabGroups.value.length > 0) return t('groups.notFound')
  return isArchivedStatus.value ? t('groups.emptyArchived') : t('groups.noGroupsYet')
})

const emptySubtitle = computed(() => {
  if (debouncedSearchQuery.value && tabGroups.value.length > 0) return t('groups.noMatch')
  return isArchivedStatus.value ? t('groups.emptyArchivedHint') : t('groups.createFirst')
})

// Refresh groups (status read from the route so tabs and back/forward agree)
const refreshGroups = async () => {
  try {
    await fetchGroups(isArchivedStatus.value ? { status: 'archived' } : {})
    loadFailed.value = false
  }
  catch (error: unknown) {
    loadFailed.value = true
    console.error('Failed to refresh groups:', error)
  }
}

const retryLoad = async () => {
  await refreshGroups()
  await restoreLostFocus()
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
    await restoreLostFocus()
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
    await restoreLostFocus()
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
