<template>
  <div class="py-6 sm:py-8">
    <UiLoadingSpinner
      v-if="isLoading"
      :text="$t('groups.loadingGroup')"
    />

    <UiEmptyState
      v-else-if="loadError"
      icon="i-lucide-users"
      :title="$t('groups.unableToLoad')"
    >
      <template #action>
        <UButton
          color="primary"
          variant="outline"
          size="sm"
          @click="retryLoad"
        >
          {{ $t('groups.retry') }}
        </UButton>
      </template>
    </UiEmptyState>

    <template v-else>
      <UiCardHeader
        :title="$t('groups.groupDetails')"
        back-to="/groups"
        class="mb-6"
      />

      <UCard
        class="sd-surface"
        :ui="{ body: 'p-4 sm:p-6' }"
      >
        <template #header>
          <GroupsSectionHeader
            :group="group"
            :alias-count="group?.useAliases ? aliasCount : null"
            :is-exporting="isExporting"
            :is-archiving="isArchiving"
            @export="handleExport"
            @archive="confirmArchiveGroup"
            @unarchive="handleUnarchiveGroup"
          />
        </template>

        <!-- Read-only notice for archived groups -->
        <UAlert
          v-if="group?.status === 'archived'"
          class="mb-4"
          color="neutral"
          variant="soft"
          icon="i-lucide-archive"
          :title="$t('groups.readOnlyBanner')"
        />

        <GroupsTabsNav :group-id="groupId" />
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
      </UCard>
    </template>
  </div>
</template>

<script setup lang="ts">
const { t } = useI18n()
const route = useRoute()
const groupId = String(route.params.id)
const { currentGroup, fetchGroup, isLoading, archiveGroup: archiveGroupAPI, unarchiveGroup: unarchiveGroupAPI } = useGroups()
const { aliases, fetchAliases } = useAliases()
const { exportToCsv, isExporting } = useImportExport(groupId)

const modal = useModal()
const isArchiving = ref(false)

const activeTab = computed(() => route.query.tab === 'stats' ? 'stats' : 'expenses')
const group = computed(() => currentGroup.value)
const aliasCount = computed(() => aliases.value?.length || 0)
const loadError = ref(false)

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

const retryLoad = async () => {
  loadError.value = false
  if (groupId) {
    await fetchGroup(groupId).catch(() => {
      loadError.value = true
    })
  }
}

onMounted(async () => {
  if (groupId) {
    try {
      await fetchGroup(groupId)
      if (group.value?.useAliases) {
        await fetchAliases(groupId)
      }
    }
    catch {
      loadError.value = true
    }
  }
})

useHead({
  title: computed(() => group.value?.name || t('groups.title')),
})

definePageMeta({
  middleware: 'auth',
})
</script>
