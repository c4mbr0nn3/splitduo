<template>
  <div>
    <!-- Everyone sees that setup is unfinished, because it blocks adding expenses; only admins can finish it.
         In an archived group nobody can, so there it would be a dead end. -->
    <UAlert
      v-if="canWrite && !group?.aliasSetupFinalized"
      class="mb-4"
      color="warning"
      variant="soft"
      icon="i-lucide-alert-triangle"
      :title="$t('groups.aliasPending')"
    >
      <template #description>
        <p>{{ $t('groups.aliasSetupNotFinalized') }}</p>
        <p
          v-if="isGroupAdmin && !hasMultiPersonAlias"
          class="mt-1"
        >
          {{ $t('groups.createMultiPersonAlias') }}
        </p>
      </template>
      <template
        v-if="isGroupAdmin"
        #actions
      >
        <UButton
          :label="$t('groups.finalizeButton')"
          class="min-w-0"
          :ui="{ label: 'text-clip whitespace-normal wrap-anywhere text-[length:min(0.875rem,6vw)]' }"
          color="neutral"
          variant="soft"
          :loading="isFinalizing"
          :disabled="!hasMultiPersonAlias || isFinalizing"
          @click="$emit('finalize')"
        />
      </template>
    </UAlert>

    <UCard
      v-if="unassignedMembers.length"
      as="section"
      class="mb-4"
      :ui="{ body: 'p-0 sm:p-0' }"
    >
      <div class="px-4 pt-4 pb-3 sm:px-6 sm:pt-5">
        <h2 class="font-display text-xl font-semibold text-highlighted">
          {{ $t('members.unassigned') }}
        </h2>
        <p class="mt-1 flex items-start gap-2 text-sm text-warning">
          <UIcon
            name="i-lucide-alert-triangle"
            class="mt-0.5 size-4 shrink-0"
            aria-hidden="true"
          />
          <span class="min-w-0">{{ $t('members.unassignedHint') }}</span>
        </p>
      </div>
      <ul class="divide-y divide-default border-t border-default">
        <li
          v-for="member in unassignedMembers"
          :key="member.id"
        >
          <GroupsMembersRow
            :member="member"
            :person-slot="personSlot(member.id)"
            :current-user-id="currentUserId"
          />
        </li>
      </ul>
    </UCard>

    <div class="grid grid-cols-1 items-start gap-4 lg:grid-cols-2">
      <UCard
        v-for="alias in aliasesWithMembers"
        :key="alias.id"
        as="section"
        :ui="{ body: 'p-0 sm:p-0' }"
      >
        <div class="flex flex-wrap items-start justify-end gap-x-2 pt-4 pb-3 ps-4 pe-2 sm:ps-6 sm:pe-3">
          <div class="flex min-h-9 min-w-0 flex-[1_1_9rem] flex-wrap items-center gap-x-3 gap-y-1.5">
            <!-- One person's avatar would only repeat the row right below -->
            <span
              v-if="alias.members.length > 1"
              class="flex flex-wrap -space-x-0.5"
              aria-hidden="true"
            >
              <UserAvatar
                v-for="member in alias.members"
                :key="member.id"
                :user="member"
                :person-slot="personSlot(member.id)"
                size="sm"
              />
            </span>
            <h2 class="min-w-0 font-display text-xl font-semibold text-highlighted wrap-anywhere">
              {{ alias.name }}
            </h2>
            <UBadge
              v-if="alias.isSingleton"
              variant="soft"
              color="neutral"
              size="sm"
              :label="$t('members.singleton')"
            />
          </div>
          <UiButtonDropdown
            v-if="isGroupAdmin"
            class="shrink-0"
            :items="getAliasItems(alias)"
            icon-only
            dropdown-icon="i-lucide-ellipsis-vertical"
            :menu-label="`${$t('common.actions')}: ${alias.name}`"
            size="sm"
            variant="ghost"
            color="neutral"
          />
        </div>

        <p
          v-if="!alias.members.length"
          class="border-t border-default px-4 py-4 text-sm text-muted sm:px-6"
        >
          {{ $t('members.noMembers') }}
        </p>
        <ul
          v-else
          class="divide-y divide-default border-t border-default"
        >
          <li
            v-for="member in alias.members"
            :key="member.id"
          >
            <GroupsMembersRow
              :member="member"
              :person-slot="personSlot(member.id)"
              :current-user-id="currentUserId"
            >
              <template
                v-if="isGroupAdmin"
                #actions
              >
                <UiButtonDropdown
                  :items="getMemberItems(alias, member)"
                  icon-only
                  dropdown-icon="i-lucide-ellipsis-vertical"
                  :menu-label="`${$t('common.actions')}: ${memberName(member)}`"
                  size="sm"
                  variant="ghost"
                  color="neutral"
                />
              </template>
            </GroupsMembersRow>
          </li>
        </ul>

        <UFormField
          v-if="isGroupAdmin && availableMembers[alias.id]?.length"
          class="border-t border-default px-4 py-4 sm:px-6"
          :label="$t('groups.addMember')"
          :name="`assign-${alias.id}`"
        >
          <div class="flex flex-wrap items-center gap-2">
            <USelect
              :model-value="selectedAssignee[alias.id]"
              :items="availableMembers[alias.id]"
              value-key="value"
              label-key="label"
              :placeholder="$t('groups.selectMember')"
              :aria-label="`${$t('groups.addMember')}: ${alias.name}`"
              class="min-w-0 flex-[1_1_9rem]"
              @update:model-value="value => selectedAssignee[alias.id] = value"
            />
            <UButton
              icon="i-lucide-user-plus"
              variant="soft"
              color="neutral"
              square
              :aria-label="`${$t('groups.addMember')}: ${alias.name}`"
              :loading="aliasLoading"
              :disabled="!selectedAssignee[alias.id]"
              @click="onAssign(alias)"
            />
          </div>
        </UFormField>
      </UCard>
    </div>

    <UiEmptyState
      v-if="!aliases.length && !aliasLoading"
      icon="i-lucide-users-round"
      :title="$t('groups.noAliasesYet')"
      :subtitle="$t('groups.noAliasesSubtitle')"
    />

    <section
      v-if="isGroupAdmin && pendingInvitations.length"
      class="mt-8"
    >
      <h2 class="font-display text-xl font-semibold text-highlighted">
        {{ $t('members.pendingInvitations') }}
      </h2>
      <UCard
        class="mt-3"
        :ui="{ body: 'p-0 sm:p-0' }"
      >
        <ul class="divide-y divide-default">
          <li
            v-for="invitation in pendingInvitations"
            :key="invitation.id"
          >
            <GroupsMembersPendingInvitationCard
              :invitation="invitation"
              :invitation-loading="invitationLoading"
              @resend="$emit('resend', $event)"
              @revoke="$emit('revoke', $event)"
            />
          </li>
        </ul>
      </UCard>
    </section>
  </div>
</template>

<script setup lang="ts">
import type { Alias, Group, Invitation } from '~/types/domain'

const { t } = useI18n()

interface FlattenedMember {
  id: string
  firstName?: string
  lastName?: string | null
  email?: string
  fullName?: string | null
  role: string
}

interface Props {
  aliases: Alias[]
  members: FlattenedMember[]
  group?: Group | null
  isGroupAdmin?: boolean
  currentUserId?: string
  groupId?: string
  aliasLoading?: boolean
  pendingInvitations?: Invitation[]
  invitationLoading?: boolean
  isFinalizing?: boolean
}
const props = withDefaults(defineProps<Props>(), {
  group: null,
  isGroupAdmin: false,
  currentUserId: '',
  groupId: '',
  aliasLoading: false,
  pendingInvitations: () => [],
  invitationLoading: false,
  isFinalizing: false,
})

const emit = defineEmits<{
  rename: [alias: Alias]
  delete: [alias: Alias]
  assign: [alias: Alias, userId: string]
  remove: [alias: Alias, userId: string]
  finalize: []
  resend: [invitation: Invitation]
  revoke: [invitation: Invitation]
  refresh: []
}>()

const { changeMemberRole } = useGroups()
const { personSlot } = useGroupPeople(() => props.groupId)
const { canWrite } = useGroupAccess(() => props.groupId)
const modal = useModal()

const memberName = (member: FlattenedMember) =>
  member.fullName || `${member.firstName} ${member.lastName || ''}`.trim()

const getRoleItems = (member: FlattenedMember) => {
  const items = []

  if (member.role === 'member') {
    items.push({
      label: t('members.promoteToAdmin'),
      icon: 'i-lucide-arrow-up-circle',
      onSelect: () => confirmRoleChange(member, 'admin'),
    })
  }
  else if (member.role === 'admin') {
    items.push({
      label: t('members.demoteToMember'),
      icon: 'i-lucide-arrow-down-circle',
      onSelect: () => confirmRoleChange(member, 'member'),
    })
  }

  return items
}

// The delete and remove items are disabled rather than the menu button: a disabled
// button loses keyboard focus.
const getMemberItems = (alias: Alias, member: FlattenedMember) => [
  ...(member.id === props.currentUserId ? [] : getRoleItems(member)),
  {
    label: t('members.removeMember'),
    icon: 'i-lucide-user-minus',
    disabled: props.aliasLoading,
    onSelect: () => emit('remove', alias, member.id),
  },
]

const getAliasItems = (alias: Alias) => [
  {
    label: t('members.renameAlias'),
    icon: 'i-lucide-pencil',
    onSelect: () => emit('rename', alias),
  },
  {
    label: t('members.deleteAlias'),
    icon: 'i-lucide-trash-2',
    color: 'error',
    disabled: props.aliasLoading,
    onSelect: () => emit('delete', alias),
  },
]

const confirmRoleChange = async (member: FlattenedMember, newRole: string) => {
  const isPromote = newRole === 'admin'
  const firstName = member.firstName || member.fullName || ''

  const confirmed = await modal.warning({
    title: isPromote ? t('members.promoteConfirmTitle') : t('members.demoteConfirmTitle'),
    content: isPromote
      ? t('members.promoteConfirmContent', { name: firstName })
      : t('members.demoteConfirmContent', { name: firstName }),
    confirmText: isPromote ? t('members.promote') : t('members.demote'),
    cancelText: t('common.cancel'),
  })

  if (!confirmed) return

  try {
    await changeMemberRole(props.groupId, member.id, newRole)
    emit('refresh')
  }
  catch {
    // Error shown via toast
  }
}

const selectedAssignee = reactive<Record<string, string | undefined>>({})

const memberMap = computed(() => {
  const map = new Map()
  for (const member of props.members) {
    map.set(member.id, member)
  }
  return map
})

const aliasesWithMembers = computed(() => {
  return props.aliases.map((alias: Alias) => {
    const enriched = (alias.members || []).map((m: { id?: string }) => {
      const rich = m.id ? memberMap.value.get(m.id) : undefined
      return rich ? { ...m, ...rich } : m
    })
    return { ...alias, members: enriched }
  })
})

const hasMultiPersonAlias = computed(() => {
  return props.aliases.some(a => (a.members?.length || 0) >= 2)
})

const assignedIds = computed(() => {
  return new Set(props.aliases.flatMap(a => a.members?.map(m => m.id) || []))
})

const unassignedMembers = computed(() => props.members.filter(m => !assignedIds.value.has(m.id)))

// Everyone starts alone in a one-person subgroup, so until setup is finalized those people can be
// moved too. Afterwards that subgroup may carry expenses, and only unassigned people are offered.
const availableMembers = computed(() => Object.fromEntries(props.aliases.map((alias: Alias) => {
  const movableIds = new Set(props.group?.aliasSetupFinalized
    ? []
    : props.aliases
        .filter(other => other.isSingleton && other.id !== alias.id)
        .flatMap(other => other.members?.map(m => m.id) || []))
  const options = props.members
    .filter(m => !assignedIds.value.has(m.id) || movableIds.has(m.id))
    .map(m => ({ value: m.id, label: memberName(m) }))
  return [alias.id, options]
})))

const onAssign = (alias: Alias) => {
  const userId = selectedAssignee[alias.id]
  if (!userId) return
  emit('assign', alias, userId)
  selectedAssignee[alias.id] = undefined
}
</script>
