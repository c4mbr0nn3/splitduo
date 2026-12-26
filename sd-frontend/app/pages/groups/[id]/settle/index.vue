<template>
  <div class="py-6 sm:py-8">
    <!-- Outside the states below, so the page keeps its title and way back when loading fails -->
    <UiCardHeader
      :title="$t('settle.title')"
      :subtitle="subtitle"
      size="lg"
      :back-to="`/groups/${groupId}`"
    />

    <div
      v-if="isLoading"
      class="mt-6 lg:w-3/5"
      role="status"
    >
      <span class="sr-only">{{ $t('settle.loading') }}</span>
      <UCard :ui="{ body: 'p-0 sm:p-0' }">
        <div class="divide-y divide-default">
          <GroupsExpenseCardSkeleton
            v-for="i in 3"
            :key="i"
          />
        </div>
      </UCard>
    </div>

    <!-- Without balances nobody knows who owes what, so it must not read as settled -->
    <UiEmptyState
      v-else-if="loadError || !balanceSummary"
      icon="i-lucide-circle-alert"
      :title="$t('groups.unableToLoad')"
    >
      <template #action>
        <UButton
          color="neutral"
          variant="soft"
          @click="retryLoad"
        >
          {{ $t('groups.retry') }}
        </UButton>
      </template>
    </UiEmptyState>

    <div
      v-else
      class="mt-6 grid grid-cols-1 gap-8 lg:grid-cols-[minmax(0,3fr)_minmax(0,2fr)] lg:items-start"
    >
      <div>
        <GroupsSettleList
          v-if="activeSuggestions.length"
          :group-id="groupId"
          :suggestions="activeSuggestions"
          :current-user-id="currentUserId"
          :is-alias-mode="isAliasMode"
          :current-alias-id="currentAliasId"
          :parties="parties"
        />
        <UCard v-else>
          <div class="flex items-start gap-3">
            <UIcon
              name="i-lucide-circle-check"
              class="mt-1 size-6 shrink-0 text-success"
              aria-hidden="true"
            />
            <div class="min-w-0">
              <h2 class="font-display text-2xl font-semibold tracking-tight text-highlighted">
                {{ $t('settle.allSettled') }}
              </h2>
              <p class="mt-1 text-base text-toned">
                {{ $t('settle.allSettledSubtitle') }}
              </p>
            </div>
          </div>
        </UCard>

        <!-- Secondary: suggested transfers are recorded from their own row, already filled in -->
        <UButton
          v-if="canWrite"
          :to="`/groups/${groupId}/settle/confirm`"
          color="neutral"
          variant="soft"
          icon="i-lucide-arrow-right-left"
          size="lg"
          class="mt-4 w-full justify-center sm:w-auto"
        >
          {{ activeSuggestions.length ? $t('settle.recordAnother') : $t('settle.recordSettlement') }}
        </UButton>
      </div>

      <section>
        <h2 class="font-display text-2xl font-semibold tracking-tight text-highlighted">
          {{ $t('settle.historyTitle') }}
        </h2>
        <UCard
          v-if="history.length"
          class="mt-3"
          :ui="{ body: 'p-0 sm:p-0' }"
        >
          <ul class="divide-y divide-default">
            <li
              v-for="row in history"
              :key="row.settlement.id"
              class="flex items-start pe-2 sm:pe-3"
            >
              <!-- The basis below is in rem, so with enlarged text the details move under the avatar -->
              <div class="flex min-w-0 flex-1 flex-wrap items-start gap-x-3 gap-y-1 py-2.5 ps-4 pe-2 sm:py-3 sm:ps-6">
                <span
                  class="mt-0.5 flex max-w-2/5 shrink-0 flex-wrap gap-y-1 -space-x-1"
                  aria-hidden="true"
                >
                  <UserAvatar
                    v-for="person in row.from.people"
                    :key="person.id"
                    :user="person"
                    :person-slot="personSlot(person.id)"
                    :size="row.from.people.length > 1 ? 'sm' : 'lg'"
                  />
                </span>
                <div class="min-w-0 flex-[1_1_9rem]">
                  <!-- The amount floats, so a long receiver name can use the full width below it -->
                  <span class="float-right ps-3 font-semibold tabular-nums text-highlighted">
                    {{ formatCurrency(row.settlement.amount) }}
                  </span>
                  <h3 class="text-base leading-6 font-medium text-highlighted wrap-break-word">
                    <!-- Kept whole, so a name moves to the next line before it breaks -->
                    <span class="inline-block max-w-full">{{ row.from.name }}</span>
                    <span class="inline-block max-w-full">
                      <UIcon
                        name="i-lucide-arrow-right"
                        class="me-1 size-4 align-[-0.15em] text-muted"
                        aria-hidden="true"
                      />
                      <span class="sr-only">{{ $t('settle.toLabel') }}</span>
                      {{ row.to.name }}
                    </span>
                  </h3>
                  <p class="flex flex-wrap gap-x-3 text-xs/4.5 text-muted">
                    <span>{{ formatDateString(row.settlement.date) }}</span>
                    <span
                      v-if="row.settlement.description"
                      class="min-w-0 wrap-break-word"
                    >{{ row.settlement.description }}</span>
                  </p>
                </div>
              </div>
              <UiButtonDropdown
                v-if="canWrite"
                class="mt-1.5 shrink-0 sm:mt-2"
                icon-only
                dropdown-icon="i-lucide-ellipsis-vertical"
                :menu-label="row.menuLabel"
                size="sm"
                variant="ghost"
                color="neutral"
                :items="row.menuItems"
                :disabled="isDeletingSettlement"
              />
            </li>
          </ul>
        </UCard>
        <p
          v-else
          class="mt-2 text-base text-toned"
        >
          {{ $t('settle.historyEmpty') }}
        </p>
      </section>
    </div>
  </div>
</template>

<script setup lang="ts">
import type { AliasBalance, AliasSettlementSuggestion, BalanceSuggestion, NormalBalance, Settlement, UserBasicInfo } from '~/types/domain'
import type { Party } from '~/components/groups/SettleList.vue'
import { formatCurrency } from '~/utils/currency'

definePageMeta({
  middleware: 'auth',
})

const { t } = useI18n()
const route = useRoute()
const groupId = String(route.params.id)
const { user } = useAuth()
const { balanceSummary, fetchBalanceSummary, isAliasMode, group, fetchGroup } = useBalances(groupId)
const { aliases, fetchAliases } = useAliases()
const { settlements, fetchSettlements, deleteSettlement } = useSettlements(groupId)
const modal = useModal()
const { canWrite } = useGroupAccess(groupId)
const { registerPeople, personSlot } = useGroupPeople(groupId)

const isLoading = ref(true)
const loadError = ref(false)
const isDeletingSettlement = ref(false)

const currentUserId = computed(() => user.value?.id || '')

const currentAliasId = computed(() => {
  if (!isAliasMode.value || !user.value?.id) return null
  const userAlias = aliases.value.find(a => a.members?.some(m => m.id === user.value!.id))
  return userAlias?.id || null
})

// Everyone who can be one side of a transfer: the members, or in a group with
// subgroups the subgroups. Keyed by user id or alias id.
const parties = computed<Record<string, Party>>(() => {
  const balances = balanceSummary.value?.balances ?? []
  if (isAliasMode.value) {
    return Object.fromEntries((balances as AliasBalance[]).map(b =>
      [b.aliasId, { name: b.aliasName || t('members.unnamedAlias'), people: b.members as UserBasicInfo[] }]))
  }
  const everyone = (balances as NormalBalance[]).map(b => b.user as UserBasicInfo)
  return Object.fromEntries(everyone.map(person => [person.id, { name: memberName(person, everyone), people: [person] }]))
})

const fullName = (person: UserBasicInfo) => `${person.firstName} ${person.lastName ?? ''}`.trim()

// First names are enough to tell people apart, unless two members share one
const memberName = (person: UserBasicInfo, everyone: UserBasicInfo[]) => {
  if (person.id === currentUserId.value) return t('expenses.you')
  const isShared = everyone.filter(other => other.firstName === person.firstName).length > 1
  return isShared ? fullName(person) : person.firstName
}

const activeSuggestions = computed(() => {
  const summary = balanceSummary.value
  if (!summary?.suggestions) return [] as BalanceSuggestion[] | AliasSettlementSuggestion[]
  return summary.suggestions as BalanceSuggestion[] | AliasSettlementSuggestion[]
})

const totalSettlementAmount = computed(() =>
  activeSuggestions.value.reduce((total, s) => total + (Number(s.amount) || 0), 0),
)

const subtitle = computed(() => {
  const name = group.value?.name ?? ''
  const count = activeSuggestions.value.length
  // The total of a single transfer is the amount already on its row
  if (isLoading.value || loadError.value || count < 2) return name
  return `${name} · ${t('settle.summaryLine', { count, amount: formatCurrency(totalSettlementAmount.value) })}`
})

// The subgroup comes first: when someone else records its payment, the user
// stored with it is only the subgroup's first member, not who really paid.
const settlementSide = (
  aliasId: string | null | undefined,
  aliasName: string | null | undefined,
  person: UserBasicInfo | null | undefined,
): Party => {
  if (aliasId) return parties.value[aliasId] ?? { name: aliasName || t('settle.someone'), people: [] }
  if (!person) return { name: t('settle.someone'), people: [] }
  // Someone who has left the group is no longer among the parties
  return parties.value[person.id] ?? { name: fullName(person) || t('settle.someone'), people: [person] }
}

const history = computed(() => (settlements.value as Settlement[]).map((settlement) => {
  const from = settlementSide(settlement.paidByAliasId, settlement.paidByAliasName, settlement.fromUser as UserBasicInfo)
  const to = settlementSide(settlement.toAliasId, settlement.toAliasName, settlement.toUser as UserBasicInfo | null)
  return {
    settlement,
    from,
    to,
    menuLabel: `${t('common.actions')}: ${from.name} → ${to.name}, ${formatCurrency(settlement.amount)}`,
    menuItems: [{
      label: t('settle.deleteButton'),
      icon: 'i-lucide-trash-2',
      color: 'error',
      onSelect: () => removeSettlement(settlement),
    }],
  }
}))

const removeSettlement = async (s: Settlement) => {
  const confirmed = await modal.error({
    title: t('settle.deleteTitle'),
    subtitle: t('settle.deleteConfirm'),
    confirmText: t('settle.deleteButton'),
    cancelText: t('common.cancel'),
  })

  if (!confirmed) return

  isDeletingSettlement.value = true
  try {
    await deleteSettlement(s.id)
    await fetchBalanceSummary()
    await fetchSettlements({ limit: 10 })
  }
  finally {
    isDeletingSettlement.value = false
    await restoreLostFocus()
  }
}

// The summary lists every current member, which is what stable colors need
watch(balanceSummary, (summary) => {
  if (!summary?.balances) return
  const memberIds = isAliasMode.value
    ? (summary.balances as AliasBalance[]).flatMap(b => (b.members as UserBasicInfo[]).map(member => member.id))
    : (summary.balances as NormalBalance[]).map(b => b.userId)
  registerPeople(memberIds)
})

const retryLoad = async () => {
  loadError.value = false
  await loadData()
  await restoreLostFocus()
}

const loadData = async () => {
  isLoading.value = true
  loadError.value = false
  try {
    await fetchGroup(groupId)
    if (isAliasMode.value) {
      await fetchAliases(groupId)
    }

    await fetchBalanceSummary()
    await fetchSettlements({ limit: 10 })
  }
  catch {
    loadError.value = true
  }
  finally {
    isLoading.value = false
  }
}

onMounted(async () => {
  await loadData()
})

useHead({
  title: computed(() => group.value?.name
    ? t('settle.titleForGroup', { name: group.value.name })
    : t('settle.title')),
})
</script>
