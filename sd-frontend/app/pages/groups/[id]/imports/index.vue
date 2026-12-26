<template>
  <div class="py-6 sm:py-8">
    <div class="mb-6 flex flex-wrap items-start gap-x-4 gap-y-5">
      <UiCardHeader
        class="min-w-full sm:min-w-0"
        :title="$t('imports.imports')"
        :subtitle="group?.name"
        :back-to="`/groups/${groupId}`"
        size="lg"
      />
      <!-- With no imports yet, the empty state below offers the same action -->
      <UButton
        v-if="canWrite && !isEmpty"
        :to="`/groups/${groupId}/imports/add`"
        icon="i-lucide-upload"
        size="lg"
        :label="$t('imports.addImport')"
        class="w-full justify-center sm:w-auto"
        :ui="{ label: 'text-clip whitespace-normal wrap-anywhere' }"
      />
    </div>

    <div
      v-if="isListPending"
      role="status"
    >
      <span class="sr-only">{{ $t('common.loading') }}</span>
      <UCard :ui="{ body: 'p-0 sm:p-0' }">
        <div class="divide-y divide-default">
          <div
            v-for="i in 3"
            :key="i"
            class="flex min-h-16 items-start justify-between gap-4 px-4 py-4 sm:px-6"
          >
            <div class="min-w-0 flex-1 space-y-2">
              <USkeleton class="h-5 w-56 max-w-full" />
              <USkeleton class="h-4 w-40 max-w-full" />
            </div>
            <USkeleton class="h-6 w-20 rounded-full" />
          </div>
        </div>
      </UCard>
    </div>

    <UiEmptyState
      v-else-if="loadFailed"
      icon="i-lucide-circle-alert"
      :title="$t('toasts.imports.loadFailed')"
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

    <!-- Rows run edge to edge, so the panel has no padding of its own -->
    <UCard
      v-else-if="imports.length"
      :ui="{ body: 'p-0 sm:p-0' }"
    >
      <ul class="divide-y divide-default">
        <li
          v-for="importItem in imports"
          :key="importItem.id"
          class="px-4 py-4 sm:px-6"
        >
          <!-- The basis is in rem, so with enlarged text the status drops below the name -->
          <div class="flex flex-wrap items-start gap-x-4 gap-y-1.5">
            <div class="min-w-0 flex-[1_1_11rem]">
              <h2 class="font-medium text-highlighted wrap-anywhere">
                {{ importItem.fileName }}
              </h2>
              <p class="mt-0.5 flex flex-wrap gap-x-3 text-sm text-muted">
                <span>{{ getImportTypeLabel(Number(importItem.importTypeId)) }}</span>
                <span>{{ $t('imports.records') }} {{ importItem.recordsCount }}</span>
                <span>
                  <span class="sr-only">{{ $t('imports.importDate') }}</span>
                  {{ formatDateString(importItem.importDate) }}
                </span>
                <span v-if="importItem.duration">{{ $t('imports.duration') }} {{ formatDuration(Number(importItem.duration)) }}</span>
              </p>
            </div>
            <UBadge
              class="shrink-0"
              :label="getStatusLabel(Number(importItem.importStatusId))"
              :variant="getStatusVariant(Number(importItem.importStatusId))"
              :color="getStatusColor(Number(importItem.importStatusId))"
            />
          </div>

          <p
            v-if="importItem.errorDetails && importItem.importStatusId === 4"
            class="mt-2 text-sm text-error wrap-anywhere"
          >
            {{ importItem.errorDetails }}
          </p>

          <div
            v-if="importItem.importStatusId === 5"
            class="mt-2 flex flex-wrap items-center gap-x-4 gap-y-3"
          >
            <p class="min-w-0 flex-[1_1_14rem] text-sm text-toned">
              {{ $t('imports.configurationDescription') }}
            </p>
            <UButton
              v-if="canWrite"
              :label="$t('imports.configure')"
              :aria-label="`${$t('imports.configure')}: ${importItem.fileName}`"
              color="neutral"
              variant="soft"
              size="sm"
              @click="continueImport(importItem)"
            />
          </div>
        </li>
      </ul>
    </UCard>

    <UiEmptyState
      v-else
      icon="i-lucide-file-text"
      :title="$t('imports.noImportsFound')"
      :subtitle="$t('imports.noImportsSubtitle')"
    >
      <template
        v-if="canWrite"
        #action
      >
        <UButton
          :to="`/groups/${groupId}/imports/add`"
          :label="$t('imports.addImport')"
          icon="i-lucide-upload"
        />
      </template>
    </UiEmptyState>

    <!-- Stays while a page loads or fails, so the control in use does not disappear -->
    <div
      v-if="Number(pagination.totalPages) > 1"
      class="mt-4 flex justify-center"
    >
      <UPagination
        v-model:page="currentPage"
        :items-per-page="Number(pagination.limit)"
        :total="Number(pagination.total)"
        :sibling-count="1"
      />
    </div>
  </div>
</template>

<script setup lang="ts">
import type { ImportStatus } from '~/types/domain'

const { t } = useI18n()
const route = useRoute()
const groupId = String(route.params.id)

const { currentGroup, fetchGroup } = useGroups()
const { canWrite } = useGroupAccess(groupId)
const { imports, fetchImports, pagination, isLoading } = useImportExport(groupId)

const group = computed(() => currentGroup.value)
const currentPage = ref(1)
const hasLoaded = ref(false)
// After a failed load an empty list does not mean there are no imports
const loadFailed = ref(false)
const isListPending = computed(() => isLoading.value || !hasLoaded.value)
const isEmpty = computed(() => !isListPending.value && !loadFailed.value && imports.value.length === 0)

// Import status mapping (based on backend ImportStatus enum)
const importStatusMap = computed<Record<number, { label: string, color: 'neutral' | 'info' | 'success' | 'error' | 'warning', variant: 'soft' }>>(() => ({
  1: { label: t('imports.pending'), color: 'neutral', variant: 'soft' },
  2: { label: t('imports.processing'), color: 'info', variant: 'soft' },
  3: { label: t('imports.completed'), color: 'success', variant: 'soft' },
  4: { label: t('imports.failed'), color: 'error', variant: 'soft' },
  5: { label: t('imports.analysisComplete'), color: 'warning', variant: 'soft' },
}))

// Import type mapping (based on backend ImportType enum)
const importTypeMap: Record<number, string> = {
  1: 'Cospend',
  2: 'SplitDuo',
  4: 'SplitDuo Alias',
}

const getStatusLabel = (statusId: number): string => {
  return (importStatusMap.value as Record<number, { label: string, color: string, variant: string }>)[statusId]?.label || t('imports.unknown')
}

const getStatusColor = (statusId: number): 'neutral' | 'info' | 'success' | 'error' | 'warning' => {
  return ((importStatusMap.value as Record<number, { label: string, color: 'neutral' | 'info' | 'success' | 'error' | 'warning', variant: string }>)[statusId]?.color || 'neutral') as 'neutral' | 'info' | 'success' | 'error' | 'warning'
}

const getStatusVariant = (statusId: number): 'soft' | 'solid' | 'outline' | 'subtle' => {
  return ((importStatusMap.value as Record<number, { label: string, color: string, variant: 'soft' | 'solid' | 'outline' | 'subtle' }>)[statusId]?.variant || 'soft') as 'soft' | 'solid' | 'outline' | 'subtle'
}

const getImportTypeLabel = (typeId: number): string => {
  return importTypeMap[typeId] || t('imports.unknown')
}

const continueImport = (importItem: ImportStatus): void => {
  // Navigate to add page with the import ID as a query parameter
  // This will allow the add page to load the existing analysis results
  navigateTo(`/groups/${groupId}/imports/add?continue=${importItem.id}`)
}

const loadImports = async () => {
  try {
    await fetchImports({ page: currentPage.value })
    loadFailed.value = false
  }
  catch {
    // Error shown via toast
    loadFailed.value = true
  }
  finally {
    hasLoaded.value = true
  }
}

const retryLoad = async () => {
  await loadImports()
  await restoreLostFocus()
}

watch(currentPage, loadImports)

onMounted(async () => {
  if (groupId) {
    await Promise.all([
      // The list is useful without the group's name; the error is shown via toast
      fetchGroup(groupId).catch(() => {}),
      loadImports(),
    ])
  }
})

useHead({
  title: computed(() => `${group.value?.name || ''} - ${t('imports.imports')}`),
})

definePageMeta({
  middleware: 'auth',
})
</script>
