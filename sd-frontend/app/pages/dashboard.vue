<template>
  <div class="py-6 sm:py-8">
    <UiCardHeader
      size="lg"
      :title="$t('dashboard.title')"
      class="mb-6"
    />

    <!-- System update banner (admins only, when a new version is available) -->
    <SystemUpdateBanner
      v-if="isGlobalAdmin && updateNotification"
      :notification="updateNotification"
    />

    <!-- Phone: balance, actions, groups. Desktop: the answer and what to do about it
         on the left, the groups behind it on the right. -->
    <div class="grid grid-cols-1 items-start gap-8 lg:grid-cols-12 lg:gap-4">
      <div class="space-y-4 lg:col-span-5">
        <!-- Without stats there is nothing true to say; the toast reports the failure -->
        <UCard v-if="showSkeleton || userStats">
          <div class="divide-y divide-default *:not-first:pt-4 *:not-last:pb-5">
            <template v-if="showSkeleton">
              <DashboardBalanceWidgetSkeleton lead />
              <DashboardBalanceWidgetSkeleton />
            </template>
            <template v-else>
              <DashboardBalanceWidget
                v-for="(total, index) in balanceTotals"
                :key="total.id"
                :lead="index === 0"
                :label="total.label"
                :groups="total.groups"
                :you-owe="total.youOwe"
                :youre-owed="total.youreOwed"
              />
            </template>
          </div>
        </UCard>

        <!-- Without groups the only action is creating one, which the empty state offers -->
        <DashboardQuickActionsCard
          v-if="groups.length > 0 || loadFailed"
          :actions="quickActions"
        />
        <DashboardQuickActionsSkeleton v-else-if="showSkeleton" />
      </div>

      <UCard class="lg:col-span-7">
        <div class="-mt-1.5 mb-2 flex flex-wrap items-center justify-between gap-x-3">
          <h2 class="min-w-0 font-display text-xl font-semibold text-highlighted">
            {{ $t('dashboard.recentGroups') }}
          </h2>
          <UButton
            size="sm"
            variant="ghost"
            color="neutral"
            class="-me-3 shrink-0"
            :label="$t('dashboard.viewAll')"
            @click="viewAllGroups"
          />
        </div>

        <div
          v-if="showSkeleton"
          class="-mb-3 divide-y divide-default"
        >
          <DashboardGroupCardSkeleton
            v-for="i in 3"
            :key="i"
          />
        </div>

        <UiEmptyState
          v-else-if="groups.length === 0"
          icon="i-lucide-users"
          :title="$t('dashboard.noGroupsTitle')"
          :subtitle="$t('dashboard.noGroupsSubtitle')"
        >
          <template #action>
            <UButton
              :label="$t('dashboard.createFirstGroup')"
              @click="createFirstGroup"
            />
          </template>
        </UiEmptyState>

        <ul
          v-else
          class="-mb-3 divide-y divide-default"
        >
          <li
            v-for="group in groups"
            :key="group.id"
          >
            <DashboardGroupCard :group="group" />
          </li>
        </ul>
      </UCard>
    </div>

    <DashboardSettleUpModal v-model:open="showSettleUp" />
    <DashboardRecurringModal v-model:open="showRecurring" />
  </div>
</template>

<script setup lang="ts">
import type { QuickAction } from '~/components/dashboard/QuickActionsCard.vue'

// Script-side usage of a component requires an explicit import (auto-import
// registration only covers template usage).
import PushOptInModal from '~/components/push/PushOptInModal.vue'

const { t } = useI18n()

const { groups, fetchGroups } = useGroups()
const { userStats, fetchUserStats } = useUsers()
const { isGlobalAdmin } = useAuth()
const { notifications, fetchSystemNotifications } = useSystemNotifications()

const updateNotification = computed(() =>
  notifications.value.find(n => n.type === 'update-available'),
)

const showSkeleton = ref(true)
// After a failed load an empty list does not mean the user has no groups
const loadFailed = ref(false)
const showSettleUp = ref(false)
const showRecurring = ref(false)

const stats = computed(() => ({
  individual: userStats.value?.individual ?? { groups: 0, youOwe: 0, youreOwed: 0 },
  alias: userStats.value?.alias ?? { groups: 0, youOwe: 0, youreOwed: 0 },
}))

// Personal and shared balances are never summed: a shared balance belongs to the
// whole subgroup. The kind with more groups leads; a kind without groups is dropped.
const balanceTotals = computed(() => {
  const personal = {
    id: 'personal',
    label: t('dashboard.personalGroups'),
    groups: Number(stats.value.individual.groups),
    youOwe: Number(stats.value.individual.youOwe),
    youreOwed: Number(stats.value.individual.youreOwed),
  }
  const shared = {
    id: 'shared',
    label: t('dashboard.sharedGroups'),
    groups: Number(stats.value.alias.groups),
    youOwe: Number(stats.value.alias.youOwe),
    youreOwed: Number(stats.value.alias.youreOwed),
  }
  if (shared.groups === 0) return [personal]
  if (personal.groups === 0) return [shared]
  return shared.groups > personal.groups ? [shared, personal] : [personal, shared]
})

onMounted(async () => {
  try {
    await withMinDuration(async () => {
      await Promise.all([fetchGroups({ limit: 3 }), fetchUserStats()])
      await fetchSystemNotifications()
    })
  }
  catch (error: unknown) {
    console.error('Failed to fetch dashboard data:', error)
    loadFailed.value = true
  }
  finally {
    showSkeleton.value = false
  }
})

const push = usePush()
const pushOptInOverlay = useOverlay().create(PushOptInModal)

onMounted(async () => {
  const groupName = consumePushOptInPending()
  if (groupName === null) return
  // Resolve server configuration before deciding: an unconfigured server
  // must not show a modal whose Enable action can only fail.
  await push.checkConfiguration()
  if (!push.shouldShowPushOptIn()) return
  // isSubscribed may still be resolving from app.vue's fire-and-forget init();
  // if the browser holds another account's subscription the Enable action
  // surfaces the 409 "subscription in use" toast — not a dead end.
  await pushOptInOverlay.open({ groupName })
})

const createFirstGroup = () => {
  navigateTo('/groups/add')
}

const viewAllGroups = () => {
  navigateTo('/groups')
}

const quickActions = computed<QuickAction[]>(() => [
  {
    id: 'add-expense',
    label: t('dashboard.addExpense'),
    icon: 'i-lucide-plus',
    to: '/expenses/add',
  },
  {
    id: 'settle-up',
    label: t('dashboard.settleUp'),
    icon: 'i-lucide-arrow-right-left',
    onClick: () => { showSettleUp.value = true },
  },
  {
    id: 'recurring',
    label: t('dashboard.recurringExpense'),
    icon: 'i-lucide-repeat',
    onClick: () => { showRecurring.value = true },
  },
  {
    id: 'create-group',
    label: t('dashboard.createNewGroup'),
    icon: 'i-lucide-users',
    to: '/groups/add',
  },
].filter(a => a.id === 'create-group' || groups.value.length > 0))

useHead({
  title: computed(() => t('dashboard.title')),
})

definePageMeta({
  middleware: 'auth',
})
</script>
