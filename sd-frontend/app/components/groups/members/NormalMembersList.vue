<template>
  <div>
    <!-- Rows run edge to edge, so the panel has no padding of its own -->
    <UCard :ui="{ body: 'p-0 sm:p-0' }">
      <ul class="divide-y divide-default">
        <li
          v-for="member in members"
          :key="member.id"
        >
          <GroupsMembersRow
            :member="member"
            :person-slot="personSlot(member.id)"
            :current-user-id="currentUserId"
          >
            <template
              v-if="isGroupAdmin && member.id !== currentUserId"
              #actions
            >
              <UiButtonDropdown
                :items="getRoleItems(member)"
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
    </UCard>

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
import type { Invitation } from '~/types/domain'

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
  members: FlattenedMember[]
  isGroupAdmin?: boolean
  currentUserId?: string
  groupId?: string
  pendingInvitations?: Invitation[]
  invitationLoading?: boolean
}
const props = withDefaults(defineProps<Props>(), {
  isGroupAdmin: false,
  currentUserId: '',
  groupId: '',
  pendingInvitations: () => [],
  invitationLoading: false,
})

const emit = defineEmits<{
  resend: [invitation: Invitation]
  revoke: [invitation: Invitation]
  refresh: []
}>()

const { changeMemberRole } = useGroups()
const { personSlot } = useGroupPeople(() => props.groupId)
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
</script>
