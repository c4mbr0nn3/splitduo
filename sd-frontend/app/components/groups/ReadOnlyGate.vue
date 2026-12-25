<template>
  <!-- Stands in for a write page of an archived group, so nobody fills in a form the API rejects -->
  <UiEmptyState
    v-if="isReadOnly"
    icon="i-lucide-archive"
    :title="$t('groups.readOnlyTitle')"
    :subtitle="$t('groups.readOnlyBanner')"
  >
    <template #action>
      <UButton
        :to="`/groups/${groupId}`"
        variant="outline"
        size="sm"
        class="mt-4"
      >
        {{ $t('groups.backToGroup') }}
      </UButton>
    </template>
  </UiEmptyState>
  <slot v-else />
</template>

<script setup lang="ts">
const props = defineProps<{ groupId?: string | null }>()

const { isReadOnly } = useGroupAccess(() => props.groupId)
</script>
