<template>
  <div class="py-6 sm:py-8">
    <UiCardHeader
      size="lg"
      :title="$t('admin.ai.title')"
      :subtitle="$t('admin.ai.subtitle')"
      back-to="/admin"
      class="mb-6"
    >
      <template #actions>
        <UButton
          icon="i-lucide-refresh-cw"
          color="neutral"
          variant="ghost"
          square
          :loading="isLoadingList || isLoadingSummary"
          :aria-label="$t('common.refresh')"
          @click="refreshAll"
        />
      </template>
    </UiCardHeader>

    <!-- Never hide the page while AI is off: the ledger still works -->
    <UAlert
      v-if="configLoaded && !aiEnabled"
      class="mb-4"
      color="warning"
      variant="soft"
      icon="i-lucide-triangle-alert"
      :title="$t('admin.ai.disabledTitle')"
      :description="$t('admin.ai.disabledSubtitle')"
    />

    <UCard>
      <!-- No figures after a failed load: zeros, or those of the previous filter, would be false -->
      <p
        v-if="summaryFailed && !isLoadingSummary"
        class="text-sm text-toned"
      >
        {{ $t('toasts.adminAiUsage.summaryLoadFailed') }}
      </p>
      <dl
        v-else
        class="grid grid-cols-[repeat(auto-fit,minmax(min(8rem,100%),1fr))] gap-x-6 gap-y-4"
      >
        <div
          v-for="stat in summaryStats"
          :key="stat.label"
        >
          <dt class="text-sm text-toned">
            {{ stat.label }}
          </dt>
          <dd class="mt-1 font-display text-2xl font-semibold tracking-tight text-highlighted sm:text-3xl">
            <USkeleton
              v-if="isLoadingSummary || !summary"
              class="h-8 w-20 max-w-full sm:h-9"
            />
            <template v-else>
              {{ stat.value }}
            </template>
          </dd>
        </div>
      </dl>

      <p
        v-if="configFailed"
        class="mt-5 border-t border-default pt-4 text-sm text-toned"
      >
        {{ $t('toasts.adminAiUsage.configLoadFailed') }}
      </p>
      <dl
        v-else-if="configItems.length"
        class="mt-5 flex flex-wrap gap-x-8 gap-y-2 border-t border-default pt-4 text-sm"
      >
        <div
          v-for="item in configItems"
          :key="item.label"
          class="flex min-w-0 flex-wrap gap-x-2"
        >
          <dt class="text-toned">
            {{ item.label }}
          </dt>
          <dd class="min-w-0 font-medium text-highlighted wrap-anywhere">
            {{ item.value }}
          </dd>
        </div>
      </dl>
    </UCard>

    <!-- The column width is in rem, so with enlarged text the fields stack -->
    <div class="mt-8 mb-4 grid grid-cols-[repeat(auto-fit,minmax(min(9rem,100%),1fr))] gap-3 sm:grid-cols-3">
      <UFormField
        :label="$t('admin.ai.filterDateRange')"
        class="col-span-full sm:col-span-1"
      >
        <USelect
          v-model="preset"
          :items="presetOptions"
          :ui="WRAPPING_SELECT"
          class="w-full"
        />
      </UFormField>
      <UFormField :label="$t('admin.ai.filterStatus')">
        <USelect
          v-model="statusFilter"
          :items="statusOptions"
          :ui="WRAPPING_SELECT"
          class="w-full"
        />
      </UFormField>
      <UFormField :label="$t('admin.ai.filterUser')">
        <USelect
          v-model="selectedUser"
          :items="userOptions"
          :ui="WRAPPING_SELECT"
          class="w-full"
        />
      </UFormField>
      <div
        v-if="preset === 'custom'"
        class="grid grid-cols-[repeat(auto-fit,minmax(min(12rem,100%),1fr))] gap-3 col-span-full sm:col-span-2"
      >
        <UFormField :label="$t('admin.ai.filterFrom')">
          <UiInputDate
            v-model="customFrom"
            size="xl"
            :label="$t('admin.ai.filterFrom')"
          />
        </UFormField>
        <UFormField :label="$t('admin.ai.filterTo')">
          <UiInputDate
            v-model="customTo"
            size="xl"
            :label="$t('admin.ai.filterTo')"
          />
        </UFormField>
      </div>
    </div>

    <UiEmptyState
      v-if="listFailed && !isLoadingList"
      icon="i-lucide-circle-alert"
      :title="$t('toasts.adminAiUsage.loadFailed')"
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
      v-else-if="hasLoaded && !isLoadingList && tableData.length === 0"
      icon="i-lucide-sparkles"
      :title="$t('admin.ai.emptyTitle')"
      :subtitle="emptySubtitle"
    />

    <!-- Rows run edge to edge, so the panel has no padding of its own -->
    <UCard
      v-else
      :ui="{ body: 'p-0 sm:p-0' }"
      :aria-busy="isLoadingList"
    >
      <div
        v-if="tableData.length === 0"
        role="status"
        class="divide-y divide-default"
      >
        <span class="sr-only">{{ $t('common.loading') }}</span>
        <div
          v-for="i in 5"
          :key="i"
          class="flex min-h-16 items-center justify-between gap-4 px-4 sm:px-6"
        >
          <USkeleton class="h-5 w-48 max-w-full" />
          <USkeleton class="h-5 w-16" />
        </div>
      </div>

      <template v-else>
        <!-- Seven columns do not fit below lg, so each call becomes a row of its own there -->
        <ul class="divide-y divide-default lg:hidden">
          <li
            v-for="(entry, index) in tableData"
            :key="index"
            class="px-4 py-3 sm:px-6"
          >
            <div class="flex flex-wrap items-baseline justify-between gap-x-4">
              <p class="min-w-0 font-medium text-highlighted wrap-anywhere">
                {{ entryUser(entry) }}
              </p>
              <p
                class="text-sm font-medium"
                :class="entry.success ? 'text-success' : 'text-error'"
              >
                {{ entryStatus(entry) }}
              </p>
            </div>
            <p class="mt-0.5 text-sm text-toned">
              {{ formatEntryTime(entry) }}
            </p>
            <p class="flex flex-wrap gap-x-3 text-sm text-muted">
              <span class="wrap-anywhere">{{ entry.feature }}</span>
              <span class="wrap-anywhere">{{ entry.model }}</span>
              <span>{{ $t('admin.ai.colLatency') }} {{ entryLatency(entry) }}</span>
              <span>{{ $t('admin.ai.colTokens') }} {{ entryTokens(entry) }}</span>
            </p>
          </li>
        </ul>
        <UTable
          class="hidden lg:block"
          :data="tableData"
          :columns="columns"
          :loading="isLoadingList"
          :ui="{ th: 'first:ps-6 last:pe-6', td: 'text-default first:ps-6 last:pe-6', separator: 'bg-(--ui-border)' }"
        />
      </template>
    </UCard>

    <div
      v-if="totalPages > 1"
      class="mt-4 flex justify-center"
    >
      <UPagination
        v-model:page="currentPage"
        :items-per-page="itemsPerPage"
        :total="Number(pagination.total)"
        :sibling-count="1"
      />
    </div>
  </div>
</template>

<script setup lang="ts">
import type { TableColumn } from '@nuxt/ui'
import type { AiUsageEntry } from '~/types/domain'

const { t, locale } = useI18n()

definePageMeta({
  middleware: ['auth', 'admin'],
  layout: 'default',
})

const {
  entries,
  summary,
  config,
  pagination,
  isLoadingList,
  isLoadingSummary,
  fetchUsage,
  fetchSummary,
  fetchConfig,
} = useAdminAiUsage()

const { users, fetchUsers } = useUsers()

// --- Load state ---
const hasLoaded = ref(false)
const listFailed = ref(false)
const summaryFailed = ref(false)

// --- Config ---
const aiEnabled = computed(() => config.value?.enabled ?? false)
const configModel = computed(() => config.value?.model ?? null)
const configHost = computed(() => config.value?.baseUrlHost ?? null)
const configLoaded = computed(() => config.value !== null)
const configFailed = computed(() => hasLoaded.value && !configLoaded.value)

// --- Filters ---
type Preset = 'last7' | 'last30' | 'last90' | 'all' | 'custom'

const preset = ref<Preset>('last30')
const statusFilter = ref<'all' | 'success' | 'failure'>('all')
const customFrom = ref<string | null>(null)
const customTo = ref<string | null>(null)

// So enlarged text is not cut off on a phone
const WRAPPING_SELECT = { value: 'overflow-visible text-start whitespace-normal' }

const presetOptions = computed(() => [
  { value: 'last7', label: t('admin.ai.presetLast7') },
  { value: 'last30', label: t('admin.ai.presetLast30') },
  { value: 'last90', label: t('admin.ai.presetLast90') },
  { value: 'all', label: t('admin.ai.presetAllTime') },
  { value: 'custom', label: t('admin.ai.presetCustom') },
] as Array<{ value: Preset, label: string }>)

const statusOptions = computed(() => [
  { value: 'all', label: t('admin.ai.statusAll') },
  { value: 'success', label: t('admin.ai.statusSuccess') },
  { value: 'failure', label: t('admin.ai.statusFailure') },
] as Array<{ value: 'all' | 'success' | 'failure', label: string }>)

const selectedUser = ref('all')

const userOptions = computed(() => [
  { value: 'all', label: t('admin.ai.filterUserAll') },
  ...users.value.map(u => ({
    value: u.id,
    label: `${u.firstName} ${u.lastName ?? ''}`.trim() || u.email,
    // Two people can share a name
    description: u.email,
  })),
])

/** Convert a `yyyy-MM-dd` string to Unix seconds (end of day for `to`). */
const toUnixSeconds = (dateStr: string, endOfDay = false): number => {
  const date = new Date(`${dateStr}T00:00:00`)
  if (endOfDay) date.setHours(23, 59, 59)
  return Math.floor(date.getTime() / 1000)
}

const presetDays: Record<Exclude<Preset, 'all' | 'custom'>, number> = {
  last7: 7,
  last30: 30,
  last90: 90,
}

const dateRange = computed(() => {
  if (preset.value === 'all') return {}
  if (preset.value === 'custom') {
    const range: { from?: number, to?: number } = {}
    if (customFrom.value) range.from = toUnixSeconds(customFrom.value)
    if (customTo.value) range.to = toUnixSeconds(customTo.value, true)
    return range
  }
  const nowSeconds = Math.floor(Date.now() / 1000)
  return {
    from: nowSeconds - presetDays[preset.value] * 86400,
    to: nowSeconds,
  }
})

// --- Pagination ---
const currentPage = ref(1)
const itemsPerPage = computed(() => Number(pagination.value.limit) || 20)
const totalPages = computed(() => Number(pagination.value.totalPages))

// --- Data loading ---
// useAdminAiUsage reports errors only in a toast. A successful request always stores
// new data, so unchanged data means that the request failed.
const fetchList = async () => {
  const previousEntries = entries.value
  await fetchUsage({
    page: currentPage.value,
    from: dateRange.value.from,
    to: dateRange.value.to,
    ...(statusFilter.value === 'all' ? {} : { success: statusFilter.value === 'success' }),
    ...(selectedUser.value === 'all' ? {} : { userId: selectedUser.value }),
  })
  listFailed.value = entries.value === previousEntries
}

const fetchAll = async () => {
  const previousSummary = summary.value
  await Promise.all([
    fetchList(),
    fetchSummary({
      from: dateRange.value.from,
      to: dateRange.value.to,
      ...(selectedUser.value === 'all' ? {} : { userId: selectedUser.value }),
    }),
  ])
  summaryFailed.value = summary.value === previousSummary
}

const refreshAll = async () => {
  await fetchAll()
}

const retryLoad = async () => {
  await fetchAll()
  await restoreLostFocus()
}

// Changing the page refetches only the ledger list.
watch(currentPage, async () => {
  await fetchList()
})

// Changing filters resets to page 1 and refetches summary + list.
watch([preset, statusFilter, selectedUser, customFrom, customTo], async () => {
  currentPage.value = 1
  await fetchAll()
})

onMounted(async () => {
  await Promise.all([
    fetchAll(),
    fetchConfig(),
  ])
  hasLoaded.value = true
  // Non-blocking: a failed users fetch must not break the page.
  fetchUsers().catch(() => {})
})

// --- Summary figures ---
const formatCount = (count: number | string) => Number(count).toLocaleString(locale.value)

const successRate = computed(() => {
  const hasFailures = Number(summary.value?.totalCalls) > 0 && Number(summary.value?.failedCalls) > 0
  const fractionDigits = hasFailures ? 1 : 0
  return Number(summary.value?.successRate ?? 0).toLocaleString(locale.value, {
    style: 'percent',
    minimumFractionDigits: fractionDigits,
    maximumFractionDigits: fractionDigits,
  })
})

const summaryStats = computed(() => [
  { label: t('admin.ai.statTotalCalls'), value: formatCount(summary.value?.totalCalls ?? 0) },
  { label: t('admin.ai.statSuccessRate'), value: successRate.value },
  { label: t('admin.ai.statTotalTokens'), value: formatCount(summary.value?.totalTokens ?? 0) },
  {
    label: t('admin.ai.statAvgLatency'),
    value: summary.value?.avgLatencyMs != null ? formatDuration(Number(summary.value.avgLatencyMs)) : '—',
  },
])

// No status while AI is off: the alert at the top of the page says so already
const configItems = computed(() => [
  { label: t('admin.ai.configStatus'), value: aiEnabled.value ? t('admin.ai.statusEnabled') : null },
  { label: t('admin.ai.configModel'), value: configModel.value },
  { label: t('admin.ai.configHost'), value: configHost.value },
].filter(item => item.value))

// Shallow copy: the composable exposes a readonly array, UTable wants a mutable one.
const tableData = computed(() => [...entries.value])

// --- Table columns ---
const formatEntryTime = (entry: AiUsageEntry): string => {
  const date = new Date(Number(entry.requestedAt) * 1000)
  return date.toLocaleString(locale.value, {
    year: 'numeric',
    month: 'short',
    day: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  })
}

const entryUser = (entry: AiUsageEntry) => entry.userDisplayName || entry.userEmail || entry.userId

const entryStatus = (entry: AiUsageEntry) =>
  entry.success ? t('admin.ai.statusSuccess') : t('admin.ai.statusFailure')

const entryLatency = (entry: AiUsageEntry) =>
  entry.latencyMs != null ? formatDuration(Number(entry.latencyMs)) : '—'

const entryTokens = (entry: AiUsageEntry) =>
  entry.totalTokens != null ? formatCount(entry.totalTokens) : '—'

const FIGURE_COLUMN = { class: { th: 'text-end', td: 'text-end' } }

const columns = computed<TableColumn<AiUsageEntry>[]>(() => [
  {
    accessorKey: 'requestedAt',
    header: t('admin.ai.colTime'),
    cell: ({ row }) => formatEntryTime(row.original),
  },
  {
    accessorKey: 'userDisplayName',
    header: t('admin.ai.colUser'),
    cell: ({ row }) => entryUser(row.original),
  },
  {
    accessorKey: 'feature',
    header: t('admin.ai.colFeature'),
  },
  {
    accessorKey: 'model',
    header: t('admin.ai.colModel'),
  },
  {
    accessorKey: 'success',
    header: t('admin.ai.colStatus'),
    cell: ({ row }) => h(
      'span',
      { class: ['font-medium', row.original.success ? 'text-success' : 'text-error'] },
      entryStatus(row.original),
    ),
  },
  {
    accessorKey: 'latencyMs',
    header: t('admin.ai.colLatency'),
    cell: ({ row }) => entryLatency(row.original),
    meta: FIGURE_COLUMN,
  },
  {
    accessorKey: 'totalTokens',
    header: t('admin.ai.colTokens'),
    cell: ({ row }) => entryTokens(row.original),
    meta: FIGURE_COLUMN,
  },
])

// --- Empty state ---
const emptySubtitle = computed(() => {
  if (configLoaded.value && !aiEnabled.value) return t('admin.ai.emptyDisabledSubtitle')
  return t('admin.ai.emptyNoRowsSubtitle')
})

useHead({
  title: computed(() => t('admin.ai.title')),
})
</script>
