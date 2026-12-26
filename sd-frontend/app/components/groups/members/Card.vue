<template>
  <UCard>
    <div class="flex flex-wrap items-center justify-between gap-3">
      <div class="flex min-w-0 items-center gap-3">
        <UserAvatar
          :user="member"
          size="lg"
          class="shrink-0"
          aria-hidden="true"
        />
        <div class="min-w-0">
          <p class="font-medium text-highlighted wrap-anywhere">
            {{ member.fullName || `${member.firstName} ${member.lastName || ''}`.trim() }}
          </p>
          <p class="text-sm text-muted wrap-anywhere">
            {{ member.email }}
          </p>
          <p
            v-if="member.aliasName"
            class="text-sm text-toned wrap-anywhere"
          >
            {{ member.aliasName }}
          </p>
        </div>
      </div>
      <UBadge
        variant="soft"
        color="neutral"
        :label="member.role"
        class="capitalize"
      />
    </div>
  </UCard>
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
  aliasName?: string
}

interface Props {
  member: FlattenedMember
}
defineProps<Props>()
</script>
