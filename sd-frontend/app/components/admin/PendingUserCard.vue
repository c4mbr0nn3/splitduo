<template>
  <!-- The bases are in rem, so with enlarged text the badge drops below the address -->
  <div class="flex min-h-16 flex-wrap items-start gap-x-4 gap-y-1.5 px-4 py-3 sm:px-6">
    <div class="min-w-0 flex-[1_1_11rem]">
      <h3 class="font-medium text-highlighted wrap-anywhere">
        {{ pending.email }}
      </h3>
      <p class="mt-0.5 text-sm text-muted wrap-break-word">
        {{ $t('admin.invitedTo') }} {{ groupNames }}
      </p>
    </div>
    <UBadge
      variant="soft"
      color="warning"
      class="shrink-0"
      :label="$t('admin.pending')"
    />
  </div>
</template>

<script setup lang="ts">
import type { PendingUser } from '~/types/domain'

interface Props {
  pending: PendingUser
}
const props = defineProps<Props>()

const groupNames = computed(() => props.pending.groups.map(group => group.name).join(', '))
</script>
