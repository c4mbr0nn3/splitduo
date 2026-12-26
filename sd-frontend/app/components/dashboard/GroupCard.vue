<template>
  <!-- The negative margin lets the hover fill breathe while text stays on the panel's edge -->
  <NuxtLink
    :to="`/groups/${group.id}`"
    class="-mx-3 flex min-h-16 items-start gap-4 rounded-2xl px-3 py-4 transition-colors hover:bg-muted active:bg-accented"
  >
    <div class="min-w-0 flex-1">
      <h3 class="truncate font-semibold text-highlighted">
        {{ group.name }}
      </h3>

      <p class="mt-0.5 flex flex-wrap items-center gap-x-1.5 text-sm text-muted">
        <template v-if="group.memberCount">
          <span>{{ $t('groups.memberCount', { count: group.memberCount }, Number(group.memberCount)) }}</span>
          <span aria-hidden="true">·</span>
        </template>
        <span>
          <!-- No room for the word on a phone, but screen readers still get it -->
          <span class="sr-only sm:not-sr-only">{{ $t('common.updated') }}</span>
          {{ formatDate(group.updatedAt) }}
        </span>
      </p>

      <UBadge
        v-if="group.useAliases && group.aliasSetupFinalized"
        variant="soft"
        color="neutral"
        icon="i-lucide-layers"
        size="sm"
        class="mt-2"
        :label="$t('groups.alias')"
      />

      <!-- Text rather than a badge: the Italian string needs to wrap -->
      <p
        v-if="group.useAliases && !group.aliasSetupFinalized"
        class="mt-1 flex items-start gap-1.5 text-sm text-warning"
      >
        <UIcon
          name="i-lucide-alert-triangle"
          class="mt-0.5 size-4 shrink-0"
        />
        {{ $t('groups.aliasPending') }}
      </p>
    </div>

    <DashboardGroupBalance :net-balance="group.netBalance" />
  </NuxtLink>
</template>

<script setup lang="ts">
import type { Group } from '~/types/domain'

interface Props {
  group: Group
}
defineProps<Props>()
</script>
