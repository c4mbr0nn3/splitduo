<template>
  <div>
    <GroupsUserBalanceCard
      v-if="mySummary && (groupStats || !showSkeleton)"
      :group-id="props.groupId"
      :balance="mySummary"
      :payers="payers"
      :group-total="groupTotal"
      :is-alias-mode="isAliasMode"
    />
    <UCard v-else-if="showSkeleton">
      <div class="grid gap-5 md:grid-cols-2 md:gap-10">
        <div class="space-y-3">
          <USkeleton class="h-5 w-24" />
          <USkeleton class="h-10 w-44 sm:h-12" />
          <USkeleton class="h-5 w-56 max-w-full" />
        </div>
        <div class="space-y-3 border-t border-default pt-5 md:border-0 md:pt-0">
          <USkeleton class="h-5 w-24" />
          <USkeleton class="h-12 rounded-xl" />
          <USkeleton class="h-6 w-56 max-w-full" />
        </div>
      </div>
    </UCard>
    <UiEmptyState
      v-else
      icon="i-lucide-bar-chart-3"
      :title="$t('expenses.noSummaryAvailable')"
      :subtitle="$t('expenses.noSummarySubtitle')"
    />

    <!-- On phones the add button comes before the list, full width -->
    <div class="mt-4 flex flex-wrap items-center gap-x-3 gap-y-5 sm:mt-8 sm:gap-y-3">
      <div
        v-if="canWrite"
        class="flex w-full flex-wrap gap-2 sm:order-last sm:w-auto"
      >
        <UButton
          icon="i-lucide-plus"
          size="lg"
          class="flex-1 justify-center"
          @click="addExpense"
        >
          {{ $t('expenses.addExpense') }}
        </UButton>
        <UiScanReceiptButton
          v-if="isAiEnabled"
          :group-id="groupId"
        />
      </div>
      <h2 class="me-auto font-display text-2xl font-semibold tracking-tight text-highlighted">
        {{ $t('expenses.title') }}
        <span
          v-if="Number(expensePagination.total) > 0"
          class="font-normal text-muted"
        >{{ expensePagination.total }}</span>
      </h2>
      <UButton
        v-if="hasFilterableList"
        class="md:hidden"
        icon="i-lucide-filter"
        :label="activeFilterCount ? $t('expenses.filtersCount', { count: activeFilterCount }) : $t('expenses.filters')"
        variant="soft"
        color="neutral"
        :aria-expanded="mobileFiltersOpen"
        @click="mobileFiltersOpen = !mobileFiltersOpen"
      />
    </div>

    <div
      class="mt-3 sm:mt-4"
      :class="hasFilterableList ? 'md:grid md:grid-cols-[17rem_minmax(0,1fr)] md:items-start md:gap-4' : ''"
    >
      <GroupsExpenseFilterCard
        v-if="hasFilterableList"
        v-model:filters="pendingFilters"
        class="md:block"
        :class="mobileFiltersOpen ? 'mb-4 md:mb-0' : 'hidden'"
        :category-options="categoryOptions"
        :member-options="memberOptions"
        :member-field="isAliasMode ? 'aliasId' : 'userId'"
        :active-filter-count="activeFilterCount"
        @apply="applyFilters"
        @clear="clearFilters"
      />
      <div>
        <!-- Rows run edge to edge, so the panel has no padding of its own -->
        <UCard
          v-if="showSkeleton || expenses.length"
          :ui="{ body: 'p-0 sm:p-0' }"
        >
          <div
            v-if="showSkeleton"
            class="divide-y divide-default"
          >
            <GroupsExpenseCardSkeleton
              v-for="i in 5"
              :key="i"
            />
          </div>
          <ul
            v-else
            class="divide-y divide-default"
          >
            <li
              v-for="expense in expenses"
              :key="expense.id"
            >
              <GroupsExpenseCard
                :expense="expense"
                :current-user="user"
                :current-user-alias-id="currentUserAliasId"
                :aliases="aliases"
                :payer-name="memberNames[expense.paidByUserId]"
                @expense-deleted="onExpenseDeleted"
              />
            </li>
          </ul>
        </UCard>
        <UiEmptyState
          v-else
          icon="i-lucide-receipt"
          :title="$t('expenses.noExpensesFound')"
          :subtitle="$t('expenses.noExpensesSubtitle')"
        />
        <div
          v-if="Number(expensePagination.totalPages) > 1"
          class="mt-6 flex justify-center"
        >
          <UPagination
            v-model:page="currentPage"
            :items-per-page="Number(expensePagination.limit)"
            :total="Number(expensePagination.total)"
            :sibling-count="1"
          />
        </div>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import type { Expense, AliasBalance, GroupMember, NormalBalance, UserBasicInfo } from '~/types/domain'
import type { Payer } from '~/components/groups/UserBalanceCard.vue'
import type { ExpenseFilters } from '~/composables/resources/useExpenses'

const { t } = useI18n()

interface Props {
  groupId: string
}
const props = defineProps<Props>()

const route = useRoute()
const router = useRouter()
const { user } = useAuth()
const { canWrite } = useGroupAccess(() => props.groupId)
const { expenses: rawExpenses, fetchExpenses, pagination: expensePagination } = useExpenses(props.groupId)
const expenses = computed(() => rawExpenses.value as unknown as Expense[])
const { balanceSummary, fetchBalanceSummary, groupStats, fetchGroupStats, isAliasMode, fetchGroup } = useBalances(props.groupId)
const { aliases, fetchAliases } = useAliases()
const { fetchGroupMembers } = useGroups()
const { categories } = useCategories()
const { isAiEnabled } = useAiStatus()
const { registerPeople, personSlot } = useGroupPeople(() => props.groupId)

const groupMembers = ref<GroupMember[]>([])
const currentPage = ref(Number(route.query.page) || 1)
const showSkeleton = ref(true)
const mobileFiltersOpen = ref(false)
const pendingFilters = ref<ExpenseFilters>({
  startDate: typeof route.query.startDate === 'string' ? route.query.startDate : undefined,
  endDate: typeof route.query.endDate === 'string' ? route.query.endDate : undefined,
  category: typeof route.query.category === 'string' ? route.query.category : undefined,
  userId: typeof route.query.userId === 'string' ? route.query.userId : undefined,
  aliasId: typeof route.query.aliasId === 'string' ? route.query.aliasId : undefined,
  search: typeof route.query.search === 'string' ? route.query.search : undefined,
})
const activeFilters = ref<ExpenseFilters>({ ...pendingFilters.value })

const buildQuery = (filters: ExpenseFilters, page: number): Record<string, string | number> => {
  const q: Record<string, string | number> = { tab: 'expenses', page }
  if (filters.startDate) q.startDate = filters.startDate
  if (filters.endDate) q.endDate = filters.endDate
  if (filters.category) q.category = filters.category
  if (filters.userId) q.userId = filters.userId
  if (filters.aliasId) q.aliasId = filters.aliasId
  if (filters.search) q.search = filters.search
  return q
}
const activeFilterCount = computed(() => Object.values(activeFilters.value).filter(Boolean).length)

// A brand-new group has nothing to narrow down
const hasFilterableList = computed(() =>
  showSkeleton.value || activeFilterCount.value > 0 || Number(expensePagination.value.total) > 0)

const summary = computed(() => balanceSummary.value)

const currentUserAliasId = computed(() => {
  if (!isAliasMode.value || !user.value?.id) return null
  const userAlias = aliases.value.find(a => a.members?.some(m => m.id === user.value!.id))
  return userAlias?.id || null
})

const mySummary = computed(() => {
  if (!summary.value) return null

  if (isAliasMode.value) {
    const aliasId = currentUserAliasId.value
    if (!aliasId) return null
    const aliasBalances = summary.value.balances as AliasBalance[]
    const my = aliasBalances.find(el => el.aliasId === aliasId)
    return my
      ? {
          balance: Number(my.balance) || 0,
          expensePaid: Number(my.expensePaid) || 0,
          expenseShare: Number(my.expenseShare) || 0,
          aliasName: my.aliasName,
        }
      : null
  }

  const normalBalances = summary.value.balances as NormalBalance[]
  const my = normalBalances.find(el => el.userId === user.value?.id)
  return my
    ? {
        balance: Number(my.balance) || 0,
        expensePaid: Number(my.expensePaid) || 0,
        expenseShare: Number(my.expenseShare) || 0,
      }
    : null
})

// First names are enough to tell people apart, unless two members share one
const memberName = (member: UserBasicInfo, everyone: UserBasicInfo[]) => {
  if (member.id === user.value?.id) return t('expenses.you')
  const isShared = everyone.filter(other => other.firstName === member.firstName).length > 1
  return isShared ? `${member.firstName} ${member.lastName ?? ''}`.trim() : member.firstName
}

const memberNames = computed<Record<string, string>>(() => {
  if (!summary.value) return {}
  const everyone = isAliasMode.value
    ? (summary.value.balances as AliasBalance[]).flatMap(b => b.members as UserBasicInfo[])
    : (summary.value.balances as NormalBalance[]).map(b => b.user as UserBasicInfo)
  return Object.fromEntries(everyone.map(member => [member.id, memberName(member, everyone)]))
})

const currentPayers = computed<Payer[]>(() => {
  if (!summary.value) return []

  const toPayer = (key: string, name: string, amount: number | string, people: UserBasicInfo[]): Payer =>
    ({ key, name, amount: Number(amount), people, slots: people.map(person => personSlot(person.id)) })

  if (isAliasMode.value) {
    return (summary.value.balances as AliasBalance[]).map(b =>
      toPayer(b.aliasId, b.aliasName || t('members.unnamedAlias'), b.expensePaid, b.members as UserBasicInfo[]))
  }

  const balances = summary.value.balances as NormalBalance[]
  const everyone = balances.map(b => b.user as UserBasicInfo)
  return balances.map(b =>
    toPayer(b.userId, memberName(b.user as UserBasicInfo, everyone), b.expensePaid, [b.user as UserBasicInfo]))
})

const sumPaid = (list: Payer[]) => list.reduce((sum, payer) => sum + payer.amount, 0)

// Balances cover current members only, while the group total also counts what
// people who have left paid. Measured only when both figures are fresh: comparing
// a new one with an old one would show the difference as paid by former members.
const paidByFormerMembers = ref(0)

const loadTotals = async () => {
  await Promise.all([fetchBalanceSummary(), fetchGroupStats()])
  const unaccounted = Number(groupStats.value?.totalAmount ?? 0) - sumPaid(currentPayers.value)
  paidByFormerMembers.value = unaccounted >= 0.01 ? unaccounted : 0
}

const payers = computed<Payer[]>(() => {
  const list = [...currentPayers.value].sort((a, b) => b.amount - a.amount)
  if (paidByFormerMembers.value > 0) {
    list.push({ key: 'former-members', name: t('expenses.leftGroup'), amount: paidByFormerMembers.value, people: [], slots: [] })
  }
  return list
})

const groupTotal = computed(() => sumPaid(payers.value))

const categoryOptions = computed(() => [
  { value: null, label: t('expenses.allCategories') },
  ...categories.value.map(c => ({ value: String(c.id), label: c.name })),
])

const memberOptions = computed(() => {
  if (!summary.value?.balances) return [{ value: null, label: t('expenses.allMembers') }]
  if (isAliasMode.value) {
    const aliasBalances = summary.value.balances as AliasBalance[]
    return [
      { value: null, label: t('expenses.allAliases') },
      ...aliasBalances.map(b => ({
        value: b.aliasId,
        label: b.aliasName,
      })),
    ]
  }
  const normalBalances = summary.value.balances as NormalBalance[]
  return [
    { value: null, label: t('expenses.allMembers') },
    ...normalBalances.map(b => ({
      value: b.userId,
      label: `${b.user.firstName} ${b.user.lastName}`,
    })),
  ]
})

const addExpense = () => {
  navigateTo(`/expenses/add?groupId=${props.groupId}`)
}

const isBadRequest = (error: unknown) =>
  error != null && typeof error === 'object' && (error as { statusCode?: number }).statusCode === 400

// Wrapper around fetchExpenses that survives a 400 from a stale filter URL
// (e.g. a bookmarked ?aliasId=/?userId= for a since-deleted payer): the backend
// rejects unknown filters instead of silently ignoring them, so clear the
// offending member filters, reset the filter state, and retry once unfiltered.
const fetchExpensesSafely = async (filters: ExpenseFilters) => {
  try {
    await fetchExpenses(filters)
  }
  catch (error: unknown) {
    if (!isBadRequest(error)) throw error
    pendingFilters.value = { ...pendingFilters.value, userId: undefined, aliasId: undefined }
    activeFilters.value = { ...activeFilters.value, userId: undefined, aliasId: undefined }
    await fetchExpenses({ ...activeFilters.value, page: currentPage.value })
  }
}

const applyFilters = async () => {
  activeFilters.value = { ...pendingFilters.value }
  currentPage.value = 1
  router.push({ query: buildQuery(activeFilters.value, 1) })
  await fetchExpensesSafely({ ...activeFilters.value, page: 1 })
  mobileFiltersOpen.value = false
}

const clearFilters = async () => {
  const empty: ExpenseFilters = { startDate: undefined, endDate: undefined, category: undefined, userId: undefined, aliasId: undefined, search: undefined }
  pendingFilters.value = { ...empty }
  activeFilters.value = { ...empty }
  currentPage.value = 1
  router.push({ query: { tab: 'expenses', page: 1 } })
  await fetchExpensesSafely({ page: 1 })
  mobileFiltersOpen.value = false
}

const onExpenseDeleted = async () => {
  await Promise.all([
    fetchExpensesSafely({ ...activeFilters.value, page: currentPage.value }),
    loadTotals(),
  ])
}

// Subgroup balances leave out members without a subgroup, such as someone who left and was
// invited again, but the list can still show expenses they paid
const loadSubgroupGroupMembers = async () => {
  try {
    groupMembers.value = await fetchGroupMembers(props.groupId) ?? []
  }
  catch {
    // Error shown via toast; only their color is missing
  }
}

watch(summary, (value) => {
  if (!value) return
  registerPeople(isAliasMode.value
    ? [...(value.balances as AliasBalance[]).flatMap(b => b.members), ...groupMembers.value]
    : (value.balances as NormalBalance[]).map(b => b.user))
})

watch(currentPage, async (newPage) => {
  router.push({ query: buildQuery(activeFilters.value, newPage) })
  await fetchExpensesSafely({ ...activeFilters.value, page: newPage })
}, { immediate: false })

onMounted(async () => {
  try {
    await withMinDuration(async () => {
      await Promise.all([
        fetchGroup(props.groupId),
        fetchExpensesSafely({ ...activeFilters.value, page: currentPage.value }),
      ])
      if (isAliasMode.value) {
        await Promise.all([fetchAliases(props.groupId), loadSubgroupGroupMembers()])
      }
      await loadTotals()
    })
  }
  finally {
    showSkeleton.value = false
  }
})
</script>
