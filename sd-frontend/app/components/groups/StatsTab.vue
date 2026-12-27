<template>
  <div class="space-y-4">
    <template v-if="isLoadingStats">
      <UCard>
        <div class="flex gap-10 sm:gap-16">
          <div
            v-for="i in 2"
            :key="i"
            class="space-y-2"
          >
            <USkeleton class="h-5 w-24" />
            <USkeleton class="h-8 w-32" />
          </div>
        </div>
      </UCard>
      <UCard>
        <USkeleton class="h-7 w-44" />
        <USkeleton class="mt-3 h-12 rounded-xl" />
        <div class="mt-6 space-y-5">
          <div
            v-for="i in 3"
            :key="i"
            class="flex items-center gap-3"
          >
            <USkeleton class="size-9 shrink-0 rounded-full" />
            <USkeleton class="h-5 w-40" />
            <USkeleton class="ms-auto h-5 w-20" />
          </div>
        </div>
      </UCard>
      <div class="grid gap-4 lg:grid-cols-12">
        <UCard class="lg:col-span-7">
          <USkeleton class="h-7 w-44" />
          <USkeleton class="mt-4 h-64 rounded-2xl" />
        </UCard>
        <UCard class="lg:col-span-5">
          <USkeleton class="h-7 w-44" />
          <div class="mt-4 space-y-5">
            <USkeleton
              v-for="i in 5"
              :key="i"
              class="h-8"
            />
          </div>
        </UCard>
      </div>
    </template>

    <template v-else-if="groupStats && hasActivity">
      <GroupsStatsCards
        :expense-count="Number(groupStats.expenseCount)"
        :group-total="groupTotal"
        :is-alias-mode="isAliasMode"
      />

      <UCard v-if="balances.length > 0">
        <GroupsStatsMemberPaidChart
          class="mb-6"
          :group-id="groupId"
          :balances="balances"
          :group-total="groupTotal"
          :is-alias-mode="isAliasMode"
        />
        <h2 class="font-display text-xl font-semibold text-highlighted">
          {{ isAliasMode ? $t('stats.aliasBalances') : $t('stats.memberBalances') }}
        </h2>
        <ul class="mt-1 -mb-3 divide-y divide-default">
          <template v-if="isAliasMode">
            <li
              v-for="balance in (balances as AliasBalance[])"
              :key="balance.aliasId"
            >
              <GroupsAliasBalanceCard
                :group-id="groupId"
                :balance="balance"
              />
            </li>
          </template>
          <template v-else>
            <li
              v-for="balance in (balances as NormalBalance[])"
              :key="balance.userId"
            >
              <GroupsMemberBalanceCard
                :group-id="groupId"
                :balance="balance"
              />
            </li>
          </template>
        </ul>
      </UCard>

      <div class="grid gap-4 lg:items-start lg:grid-cols-12">
        <GroupsStatsMonthlyChart
          v-if="groupStats.monthlyBreakdown?.length"
          class="min-w-0 lg:col-span-7"
          :monthly-breakdown="groupStats.monthlyBreakdown as MonthlyStat[]"
        />
        <GroupsStatsCategoryChart
          v-if="groupStats.categoryBreakdown?.length"
          class="min-w-0 lg:col-span-5"
          :category-breakdown="groupStats.categoryBreakdown as CategoryStat[]"
        />
      </div>
    </template>

    <UiEmptyState
      v-else-if="groupStats"
      icon="i-lucide-bar-chart-3"
      :title="$t('stats.noStatsAvailable')"
      :subtitle="$t('stats.noStatsSubtitle')"
    />

    <!-- Nothing came back, which does not mean the group has no expenses -->
    <UiEmptyState
      v-else
      icon="i-lucide-bar-chart-3"
      :title="$t('toasts.balances.statsLoadFailed')"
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

    <!-- The stats endpoint has no balances for subgroups. Shown without expenses too:
         a settlement alone can already leave a balance. -->
    <p
      v-if="!isLoadingStats && groupStats && isAliasMode && balances.length === 0"
      class="flex flex-wrap items-center justify-center gap-x-3 gap-y-1 text-center text-sm text-toned"
    >
      {{ $t('stats.aliasBalancesUnavailableSubtitle') }}
      <UButton
        :to="`/groups/${groupId}/settle`"
        color="neutral"
        variant="ghost"
        size="sm"
        trailing-icon="i-lucide-arrow-right"
        :label="$t('settle.viewAll')"
      />
    </p>
  </div>
</template>

<script setup lang="ts">
import type { AliasBalance, Balance, CategoryStat, MonthlyStat, NormalBalance } from '~/types/domain'

interface Props {
  groupId: string
}
const props = defineProps<Props>()

const { groupStats, fetchGroupStats, isLoading: isLoadingStats, isAliasMode, fetchGroup } = useBalances(props.groupId)
const { registerPeople } = useGroupPeople(() => props.groupId)

const groupTotal = computed(() => Number(groupStats.value?.totalAmount ?? 0))

// Biggest payer first, so the rows follow the order of the bar above them
const balances = computed(() =>
  ([...(groupStats.value?.balances ?? [])] as Balance[])
    .sort((a, b) => Number(b.expensePaid) - Number(a.expensePaid)))

// A settlement moves balances without being an expense, so both are checked
const hasActivity = computed(() =>
  Number(groupStats.value?.expenseCount ?? 0) > 0
  || balances.value.some(balance => Math.round(Number(balance.balance) * 100) !== 0))

// The stats list every current member, which is what stable colors need
watch(balances, (list) => {
  registerPeople(isAliasMode.value
    ? (list as AliasBalance[]).flatMap(balance => balance.members.map(member => member.id ?? ''))
    : (list as NormalBalance[]).map(balance => balance.userId))
})

// fetchGroup populates currentGroup, which isAliasMode depends on
// (useGroups state is per-call, not shared). Kept parallel with
// fetchGroupStats so the loading skeleton appears immediately.
const loadStats = async () => {
  try {
    await Promise.all([fetchGroup(props.groupId), fetchGroupStats()])
  }
  catch {
    // Error shown via toast
  }
}

const retryLoad = async () => {
  await loadStats()
  await restoreLostFocus()
}

onMounted(loadStats)
</script>
