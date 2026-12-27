<template>
  <!-- With enlarged text the name moves below the avatar, where words fit without breaking -->
  <span class="flex min-w-0 flex-wrap items-center gap-x-3 gap-y-1">
    <span
      class="flex max-w-24 shrink-0 flex-wrap gap-y-0.5 -space-x-1"
      :class="muted ? '[&_img]:grayscale' : ''"
      aria-hidden="true"
    >
      <UserAvatar
        v-for="person in people"
        :key="person.id"
        :user="person"
        :person-slot="muted ? null : person.slot"
        :size="people.length >= 3 ? 'xs' : 'md'"
      />
      <UAvatar
        v-if="people.length === 0"
        icon="i-lucide-user"
        size="md"
        class="bg-accented"
      />
    </span>
    <span class="min-w-0 flex-[1_1_3rem]">
      <span
        class="block text-base/5 font-medium wrap-break-word"
        :class="muted ? 'text-muted' : 'text-highlighted'"
      >{{ name }}</span>
      <span
        v-if="detail || isCurrentUser"
        class="mt-0.5 flex flex-wrap items-center gap-x-2 text-sm font-normal text-muted tabular-nums"
      >
        <UBadge
          v-if="isCurrentUser"
          color="neutral"
          variant="soft"
          size="sm"
          :label="$t('expenses.you')"
        />
        {{ detail }}
      </span>
      <span
        v-if="warning"
        class="block text-sm font-normal text-warning"
      >{{ warning }}</span>
    </span>
  </span>
</template>

<script setup lang="ts">
export interface SplitPersonInfo {
  id: string
  firstName?: string | null
  lastName?: string | null
  hasAvatar?: boolean
  /** The person's color in the group; null for someone who is not in it */
  slot: number | null
}

interface Props {
  name: string
  /** One person, or everyone in a subgroup; empty when they are no longer known */
  people: SplitPersonInfo[]
  isCurrentUser?: boolean
  detail?: string
  warning?: string
  /** Not taking part in the split. Drops the person's color, as fading it would make the initials hard to read. */
  muted?: boolean
}
withDefaults(defineProps<Props>(), {
  detail: '',
  warning: '',
})
</script>
