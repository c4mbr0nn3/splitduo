<template>
  <div class="py-6 sm:py-8">
    <UiLoadingSpinner
      v-if="isLoadingPage"
      :text="$t('groups.loadingGroup')"
    />

    <UiEmptyState
      v-else-if="loadError"
      icon="i-lucide-users"
      :title="$t('groups.unableToLoad')"
    >
      <template #action>
        <UButton
          color="neutral"
          variant="soft"
          @click="loadGroup"
        >
          {{ $t('groups.retry') }}
        </UButton>
      </template>
    </UiEmptyState>

    <template v-else>
      <GroupsSectionHeader
        :group="group"
        :alias-count="group?.useAliases ? aliasCount : null"
        :is-exporting="isExporting"
        :is-archiving="isArchiving"
        @export="handleExport"
        @archive="confirmArchiveGroup"
        @unarchive="handleUnarchiveGroup"
      />

      <!-- Read-only notice for archived groups -->
      <UAlert
        v-if="group?.status === 'archived'"
        class="mt-4"
        color="neutral"
        variant="soft"
        icon="i-lucide-archive"
        :title="$t('groups.readOnlyBanner')"
      />

      <GroupsTabsNav
        :group-id="groupId"
        class="my-4 sm:mt-6"
      />
      <Transition
        name="sd-fade"
        mode="out-in"
      >
        <GroupsExpensesTab
          v-if="activeTab === 'expenses'"
          :key="'expenses'"
          :group-id="groupId"
        />
        <GroupsStatsTab
          v-else-if="activeTab === 'stats'"
          :key="'stats'"
          :group-id="groupId"
        />
      </Transition>
    </template>
  </div>
</template>

<script setup lang="ts">
const { t } = useI18n()
const route = useRoute()
const groupId = String(route.params.id)
const { currentGroup, fetchGroup, archiveGroup: archiveGroupAPI, unarchiveGroup: unarchiveGroupAPI } = useGroups()
const { aliases, fetchAliases } = useAliases()
const { exportToCsv, isExporting } = useImportExport(groupId)

const modal = useModal()
const isArchiving = ref(false)

const activeTab = computed(() => route.query.tab === 'stats' ? 'stats' : 'expenses')
const group = computed(() => currentGroup.value)
const aliasCount = computed(() => aliases.value?.length || 0)
const loadError = ref(false)
// Not useGroups' isLoading: that one starts as false and turns true again while
// archiving, and every flip would remount the open tab and reload its data.
const isLoadingPage = ref(true)

const handleExport = async () => {
  try {
    await exportToCsv()
  }
  catch (error: unknown) {
    console.error('Failed to export group data:', error)
  }
}

// Archive/unarchive confirmation lives here, not in SectionHeader, because the
// page owns the useGroups() instance the handlers call.
//
// This confirmation never mentions unsettled balances (groups.unsettledWarning):
// GetGroupAsync's DTO omits NetBalance, so it would always be 0 — the list-page
// confirmation is the one that warns.
const confirmArchiveGroup = async () => {
  const confirmed = await modal.confirm({
    title: t('groups.archiveTitle'),
    subtitle: t('groups.archiveConfirm'),
    content: t('groups.archiveContent', { name: group.value?.name || '' }),
    confirmText: t('groups.archive'),
    cancelText: t('common.cancel'),
  })

  if (confirmed) {
    await toggleArchive(archiveGroupAPI)
  }
}

// Unarchive is low-risk and reversible, so it goes without a confirmation
const handleUnarchiveGroup = async () => {
  await toggleArchive(unarchiveGroupAPI)
}

const toggleArchive = async (toggle: (id: string) => Promise<unknown>) => {
  isArchiving.value = true
  try {
    await toggle(groupId)
    await fetchGroup(groupId)
  }
  catch {
    // Errors shown via toast
  }
  finally {
    isArchiving.value = false
  }
}

const loadGroup = async () => {
  loadError.value = false
  isLoadingPage.value = true
  try {
    await fetchGroup(groupId)
    // The tabs do not need the subgroups, so they need not wait for them
    isLoadingPage.value = false
    if (group.value?.useAliases) {
      await fetchAliases(groupId)
    }
  }
  catch {
    loadError.value = true
  }
  finally {
    isLoadingPage.value = false
  }
}

onMounted(loadGroup)

useHead({
  title: computed(() => group.value?.name || t('groups.title')),
})

definePageMeta({
  middleware: 'auth',
})
</script>
