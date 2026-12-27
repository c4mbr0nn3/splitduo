<template>
  <!-- The bases are in rem, so with enlarged text the actions drop below the person instead of squeezing the name -->
  <div class="flex min-h-16 flex-wrap items-center justify-end gap-x-2 py-2.5 ps-4 pe-2 sm:ps-6 sm:pe-3">
    <div class="flex min-w-0 flex-[1_1_11rem] items-center gap-3">
      <UserAvatar
        :user="member"
        :person-slot="personSlot"
        size="lg"
        class="shrink-0"
        aria-hidden="true"
      />
      <!-- Names wrap rather than truncate: this page is where people learn who is who -->
      <div class="min-w-0 flex-1">
        <div class="flex flex-wrap items-center gap-x-2 gap-y-0.5">
          <p class="min-w-0 font-medium text-highlighted wrap-anywhere">
            {{ member.fullName || `${member.firstName} ${member.lastName || ''}`.trim() }}
          </p>
          <UBadge
            v-if="isCurrentUser"
            size="sm"
            variant="soft"
            color="neutral"
            :label="$t('members.you')"
          />
          <UBadge
            v-if="member.role === 'admin'"
            size="sm"
            variant="soft"
            color="neutral"
            :label="$t('admin.admin')"
            class="max-w-full"
            :ui="{ label: 'text-clip whitespace-normal wrap-anywhere text-[length:min(0.75rem,5vw)]' }"
          />
        </div>
        <p class="text-sm text-muted wrap-anywhere">
          {{ member.email }}
        </p>
      </div>
    </div>

    <div
      v-if="$slots.actions"
      class="flex shrink-0 items-center gap-2"
    >
      <slot name="actions" />
    </div>
  </div>
</template>

<script setup lang="ts">
interface FlattenedMember {
  id: string
  firstName?: string
  lastName?: string | null
  email?: string
  fullName?: string | null
  hasAvatar?: boolean
  role: string
}

interface Props {
  member: FlattenedMember
  currentUserId?: string
  /** The person's color in this group; neutral without it */
  personSlot?: number | null
}
const props = withDefaults(defineProps<Props>(), {
  currentUserId: '',
  personSlot: null,
})

const isCurrentUser = computed(() => props.currentUserId && props.member.id === props.currentUserId)
</script>
