<template>
  <UAvatar
    :src="src ?? undefined"
    :alt="displayName"
    :size="size"
    :ui="ui"
    role="img"
    :aria-label="displayName"
  >
    <template #default>
      <span
        class="h-full w-full rounded-full flex items-center justify-center font-semibold text-[0.8em]"
        :class="personFill(personSlot)"
      >{{ initials }}</span>
    </template>
  </UAvatar>
</template>

<script setup lang="ts">
import { personFill, personRing } from '~/utils/personColor'

interface UserLike {
  id: string
  firstName?: string | null
  lastName?: string | null
  email?: string | null
  fullName?: string | null
  hasAvatar?: boolean
}

interface Props {
  user: UserLike
  size?: 'xs' | 'sm' | 'md' | 'lg' | 'xl' | '2xl' | '3xl'
  /** The person's color in the group being shown. Leave out outside a group: the avatar is then neutral. */
  personSlot?: number | null
}

function getInitials(user: UserLike): string {
  const first = user.firstName?.trim()
  const last = user.lastName?.trim()
  if (first && last) return (first[0]?.toUpperCase() ?? '') + (last[0]?.toUpperCase() ?? '')
  const displayName = user.fullName?.trim() || `${first || ''} ${last || ''}`.trim()
  if (displayName) {
    return displayName.split(/\s+/).filter(Boolean).slice(0, 2)
      .map(part => part[0]?.toUpperCase() ?? '').join('')
  }
  if (user.email?.trim()) return user.email.trim()[0]?.toUpperCase() ?? '?'
  return '?'
}

const props = withDefaults(defineProps<Props>(), {
  size: 'md',
  personSlot: null,
})

const { getAvatarUrl } = useUserAvatar()

// Blob URL of the user's avatar image (caller must revoke)
const src = ref<string | null>(null)

// A photo hides the fill, so the person's color moves to a ring around it
const ui = computed(() => ({
  root: src.value && props.personSlot ? `ring-2 ${personRing(props.personSlot)}` : '',
  fallback: 'font-semibold uppercase',
}))

const displayName = computed(() =>
  props.user.fullName?.trim()
  || `${props.user.firstName || ''} ${props.user.lastName || ''}`.trim()
  || props.user.email?.trim()
  || '?',
)

const initials = computed(() => getInitials(props.user))

function revokeSrc() {
  if (src.value) {
    window.URL.revokeObjectURL(src.value)
    src.value = null
  }
}

async function loadAvatar() {
  if (!props.user.hasAvatar) {
    revokeSrc()
    return
  }
  const url = await getAvatarUrl(props.user.id)
  revokeSrc()
  src.value = url
}

watch(
  [() => props.user.id, () => props.user.hasAvatar],
  () => { void loadAvatar() },
  { immediate: true },
)

onUnmounted(() => {
  revokeSrc()
})
</script>
