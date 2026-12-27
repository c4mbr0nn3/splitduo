<template>
  <div class="flex min-h-16 flex-wrap items-center justify-end gap-x-2 py-2.5 ps-4 pe-2 sm:ps-6 sm:pe-3">
    <div class="flex min-w-0 flex-[1_1_11rem] items-center gap-3">
      <UserAvatar
        :user="invitee"
        size="lg"
        class="shrink-0"
        aria-hidden="true"
      />
      <div class="min-w-0 flex-1">
        <p class="text-sm font-medium text-highlighted wrap-anywhere">
          {{ invitation.email }}
        </p>
        <p class="text-sm text-muted">
          {{ $t('members.pending') }} · {{ $t('members.invited', { date: formatDate(invitation.invitedAt) }) }}
        </p>
      </div>
    </div>
    <div class="flex shrink-0 items-center gap-2">
      <UButton
        icon="i-lucide-refresh-cw"
        variant="ghost"
        color="neutral"
        size="sm"
        square
        :aria-label="`${$t('members.resendInvitation')}: ${invitation.email}`"
        :loading="invitationLoading"
        @click="$emit('resend', invitation)"
      />
      <UButton
        icon="i-lucide-x"
        variant="ghost"
        color="neutral"
        size="sm"
        square
        :aria-label="`${$t('members.revokeInvitation')}: ${invitation.email}`"
        :loading="invitationLoading"
        @click="$emit('revoke', invitation)"
      />
    </div>
  </div>
</template>

<script setup lang="ts">
import type { Invitation } from '~/types/domain'
import { formatDate } from '~/utils/date'

interface Props {
  invitation: Invitation
  invitationLoading?: boolean
}
const props = withDefaults(defineProps<Props>(), {
  invitationLoading: false,
})

// Not a member yet, so there is no user behind the avatar: it shows the first letter of the email
const invitee = computed(() => ({ id: props.invitation.id, email: props.invitation.email }))

defineEmits<{
  resend: [invitation: Invitation]
  revoke: [invitation: Invitation]
}>()
</script>
