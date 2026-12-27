<template>
  <div class="space-y-8">
    <section
      v-for="section in sections"
      :key="section.title"
    >
      <h2 class="font-display text-2xl font-semibold tracking-tight text-highlighted">
        {{ section.title }}
      </h2>
      <!-- Rows run edge to edge, so the panel has no padding of its own -->
      <UCard
        class="mt-3"
        :ui="{ body: 'p-0 sm:p-0' }"
      >
        <ul class="divide-y divide-default">
          <li
            v-for="item in section.items"
            :key="item.key"
          >
            <component
              :is="suggestionTag"
              v-bind="linkProps(item.link)"
              class="group flex min-h-16 items-center gap-2 py-3 ps-4 pe-3 sm:ps-6 sm:pe-5 transition-colors"
              :class="isReadOnly ? '' : 'rounded-2xl hover:bg-muted focus-visible:-outline-offset-2'"
            >
              <div class="min-w-0 flex-1">
                <div
                  v-if="item.isOutgoing || item.isIncoming"
                  class="mb-2 flex flex-wrap items-center justify-between gap-x-3 gap-y-1"
                >
                  <p class="text-sm text-toned">
                    {{ item.isOutgoing ? $t('balance.youOwe') : $t('balance.youreOwed') }}
                  </p>
                  <!-- Only looks like a button: the whole row is the link, and a link cannot hold another control -->
                  <span
                    v-if="!isReadOnly"
                    class="flex items-center gap-1 rounded-full bg-raised py-1 ps-3 pe-2 text-sm font-medium text-highlighted transition-colors group-hover:bg-accented"
                  >
                    {{ $t('settle.record') }}
                    <UIcon
                      name="i-lucide-chevron-right"
                      class="size-4 shrink-0"
                      aria-hidden="true"
                    />
                  </span>
                </div>
                <!-- Phones: the amount ends the payer's line, so the receiver's name gets a full line.
                     From sm up everything sits on one line. -->
                <div class="flex flex-wrap items-center gap-x-2 gap-y-1.5">
                  <!-- Several avatars can leave no room for the name, which then goes below them -->
                  <div
                    v-for="side in item.sides"
                    :key="side.role"
                    class="flex max-w-full min-w-0 items-center gap-x-2 gap-y-1"
                    :class="[
                      side.role === 'from' ? 'flex-[1_1_6rem] sm:flex-initial' : 'order-last basis-full sm:order-none sm:basis-auto',
                      side.party.people.length > 1 ? 'flex-wrap' : '',
                    ]"
                  >
                    <UIcon
                      v-if="side.role === 'to'"
                      name="i-lucide-arrow-right"
                      class="size-4 shrink-0 text-muted"
                      aria-hidden="true"
                    />
                    <span class="sr-only">{{ side.role === 'from' ? $t('settle.fromLabel') : $t('settle.toLabel') }}</span>
                    <span
                      v-if="side.party.people.length"
                      class="flex max-w-full flex-wrap gap-y-1 -space-x-1"
                      aria-hidden="true"
                    >
                      <UserAvatar
                        v-for="person in side.party.people"
                        :key="person.id"
                        :user="person"
                        :person-slot="personSlot(person.id)"
                        size="sm"
                      />
                    </span>
                    <span class="min-w-0 text-base font-medium text-highlighted wrap-break-word">{{ side.party.name }}</span>
                  </div>
                  <span class="ms-auto shrink-0 text-lg/7 font-semibold tabular-nums text-highlighted">
                    {{ formatCurrency(item.amount) }}
                  </span>
                </div>
              </div>
              <UIcon
                v-if="!isReadOnly && !item.isOutgoing && !item.isIncoming"
                name="i-lucide-chevron-right"
                class="size-5 shrink-0 text-muted"
                aria-hidden="true"
              />
            </component>
          </li>
        </ul>
      </UCard>
    </section>
  </div>
</template>

<script setup lang="ts">
import type { BalanceSuggestion, AliasSettlementSuggestion, UserBasicInfo } from '~/types/domain'
import { formatCurrency } from '~/utils/currency'

/** One side of a transfer: a member, or a subgroup with its members. */
export interface Party {
  name: string
  people: UserBasicInfo[]
}

interface Props {
  groupId: string
  suggestions: BalanceSuggestion[] | AliasSettlementSuggestion[]
  currentUserId: string
  isAliasMode: boolean
  currentAliasId?: string | null
  /** By user id, or by alias id in a group with subgroups */
  parties?: Record<string, Party>
}

const props = withDefaults(defineProps<Props>(), {
  currentAliasId: null,
  parties: () => ({}),
})

const { t } = useI18n()
const { isReadOnly } = useGroupAccess(() => props.groupId)
const { personSlot } = useGroupPeople(() => props.groupId)

// A suggestion links to recording the settlement; an archived group only shows it.
const NuxtLink = resolveComponent('NuxtLink')
const suggestionTag = computed(() => isReadOnly.value ? 'div' : NuxtLink)
const linkProps = (to: string) => isReadOnly.value ? {} : { to }

interface NormalizedSuggestion {
  key: string
  sides: { role: 'from' | 'to', party: Party }[]
  amount: number
  isOutgoing: boolean
  isIncoming: boolean
  link: string
}

const isAliasSuggestion = (s: BalanceSuggestion | AliasSettlementSuggestion): s is AliasSettlementSuggestion => {
  return props.isAliasMode && 'fromAliasId' in s
}

const isCurrentUserDebtor = (s: BalanceSuggestion | AliasSettlementSuggestion): boolean => {
  if (isAliasSuggestion(s)) {
    return s.fromAliasId === props.currentAliasId
  }
  return s.fromUserId === props.currentUserId
}

const isCurrentUserCreditor = (s: BalanceSuggestion | AliasSettlementSuggestion): boolean => {
  if (isAliasSuggestion(s)) {
    return s.toAliasId === props.currentAliasId
  }
  return s.toUserId === props.currentUserId
}

const toParty = (id: string, fallbackName?: string): Party =>
  props.parties[id] ?? { name: fallbackName || t('settle.someone'), people: [] }

const toSides = (fromId: string, toId: string, fromName?: string, toName?: string): NormalizedSuggestion['sides'] => [
  { role: 'from', party: toParty(fromId, fromName) },
  { role: 'to', party: toParty(toId, toName) },
]

const normalize = (s: BalanceSuggestion | AliasSettlementSuggestion, index: number): NormalizedSuggestion => {
  if (isAliasSuggestion(s)) {
    return {
      key: `${s.fromAliasId}-${s.toAliasId}-${index}`,
      sides: toSides(s.fromAliasId, s.toAliasId, s.fromAliasName, s.toAliasName),
      amount: Number(s.amount) || 0,
      isOutgoing: isCurrentUserDebtor(s),
      isIncoming: isCurrentUserCreditor(s),
      link: `/groups/${props.groupId}/settle/confirm?fromAlias=${s.fromAliasId}&toAlias=${s.toAliasId}&amount=${s.amount}`,
    }
  }

  const normal = s as BalanceSuggestion
  return {
    key: `${normal.fromUserId}-${normal.toUserId}-${index}`,
    sides: toSides(normal.fromUserId, normal.toUserId),
    amount: Number(normal.amount) || 0,
    isOutgoing: isCurrentUserDebtor(normal),
    isIncoming: isCurrentUserCreditor(normal),
    link: `/groups/${props.groupId}/settle/confirm?from=${normal.fromUserId}&to=${normal.toUserId}&amount=${normal.amount}`,
  }
}

const normalized = computed(() => props.suggestions.map((s, index) => normalize(s, index)))

const yourSuggestions = computed(() =>
  normalized.value
    .filter(item => item.isOutgoing || item.isIncoming)
    .sort((a, b) => Number(b.isOutgoing) - Number(a.isOutgoing)),
)

const otherSuggestions = computed(() =>
  normalized.value.filter(item => !item.isOutgoing && !item.isIncoming),
)

const sections = computed(() => [
  { title: t('settle.yourSettlements'), items: yourSuggestions.value },
  { title: t('settle.otherSettlements'), items: otherSuggestions.value },
].filter(section => section.items.length))
</script>
