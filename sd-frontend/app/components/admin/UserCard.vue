<template>
  <!-- The menu sits beside the link, not inside it: a button nested in a link is unusable by keyboard -->
  <div class="@container flex items-start pe-2 transition-colors hover:bg-muted sm:pe-3">
    <NuxtLink
      :to="`/admin/users/${user.id}/edit`"
      class="flex min-h-16 min-w-0 flex-1 items-start gap-3 rounded-2xl py-3 ps-4 pe-2 focus-visible:-outline-offset-2 sm:ps-6"
    >
      <!-- With enlarged text the name needs the room more than the avatar does -->
      <UserAvatar
        :user="user"
        size="lg"
        class="mt-0.5 shrink-0 @max-[16rem]:hidden"
        aria-hidden="true"
      />

      <!-- The bases are in rem, so with enlarged text the dates drop below the person -->
      <div class="flex min-w-0 flex-1 flex-wrap items-start gap-x-6 gap-y-1">
        <div class="min-w-0 flex-[1_1_9rem]">
          <div class="flex flex-wrap items-center gap-x-2 gap-y-0.5">
            <h2 class="min-w-0 font-medium text-highlighted wrap-anywhere">
              {{ userName }}
            </h2>
            <UBadge
              v-if="isSameUser"
              size="sm"
              color="neutral"
              variant="soft"
              :label="$t('members.you')"
            />
            <UBadge
              v-if="user.globalRoleId == UserRole.SYSTEM_ADMIN"
              size="sm"
              color="neutral"
              variant="soft"
              class="max-w-full"
              :ui="{ label: 'text-clip whitespace-normal wrap-anywhere text-[length:min(0.75rem,5vw)]' }"
              :label="$t('admin.admin')"
            />
          </div>
          <p class="text-sm text-muted wrap-anywhere">
            {{ user.email }}
          </p>
          <p
            v-if="user.pendingEmail"
            class="mt-0.5 text-sm text-warning wrap-anywhere"
          >
            {{ $t('admin.pendingEmail', { email: user.pendingEmail }) }}
          </p>
        </div>

        <p class="flex flex-wrap gap-x-3 text-sm text-muted sm:flex-col sm:items-end">
          <span>{{ $t('admin.created', { date: formatDate(user.createdAt) }) }}</span>
          <!-- One date is enough where every row counts -->
          <span class="hidden sm:inline">{{ $t('admin.updated', { date: formatDate(user.updatedAt) }) }}</span>
        </p>
      </div>
    </NuxtLink>

    <!-- Nobody may act on their own account here; the space keeps the dates aligned -->
    <div class="mt-3 w-9 shrink-0">
      <UiButtonDropdown
        v-if="!isSameUser"
        icon-only
        dropdown-icon="i-lucide-ellipsis-vertical"
        :menu-label="`${$t('common.actions')}: ${userName}`"
        size="sm"
        variant="ghost"
        color="neutral"
        :items="dropdownItems"
        :disabled="isDeleting || isRevokingTokens || isChangingRole"
      />
    </div>
  </div>
</template>

<script setup lang="ts">
import type { User } from '~/types/domain'

const { t } = useI18n()

interface Props {
  user: User
  isDeleting?: boolean
  isRevokingTokens?: boolean
}
const props = withDefaults(defineProps<Props>(), {
  isDeleting: false,
  isRevokingTokens: false,
})

const emit = defineEmits<{
  'edit': []
  'revoke-tokens': [user: User]
  'delete': [user: User]
  'refresh': []
}>()

const { user: authUser } = useAuth()
const modal = useModal()
const { changeUserRole } = useUsers()

const isSameUser = computed(() => {
  return authUser.value?.id === props.user.id
})

const userName = computed(() =>
  props.user.fullName || `${props.user.firstName} ${props.user.lastName || ''}`.trim())

const isChangingRole = ref(false)

const confirmDeleteUser = async () => {
  const confirmed = await modal.error({
    title: t('admin.deleteUser'),
    subtitle: t('admin.deleteUserConfirm'),
    content: t('admin.deleteUserContent', { name: userName.value }),
    confirmText: t('admin.deleteUserButton'),
    cancelText: t('common.cancel'),
  })

  if (confirmed) {
    emit('delete', props.user)
  }
}

const confirmRevokeTokens = async () => {
  const confirmed = await modal.warning({
    title: t('admin.revokeTokensTitle'),
    subtitle: t('admin.revokeTokensSubtitle'),
    content: t('admin.revokeTokensContent', { name: userName.value }),
    confirmText: t('admin.revokeTokensButton'),
    cancelText: t('common.cancel'),
  })

  if (confirmed) {
    emit('revoke-tokens', props.user)
  }
}

const confirmPromote = async () => {
  const firstName = props.user.firstName || props.user.fullName || ''

  const confirmed = await modal.warning({
    title: t('admin.promoteToSystemAdmin'),
    content: t('admin.promoteConfirmContent', { name: firstName }),
    confirmText: t('admin.promote'),
    cancelText: t('common.cancel'),
  })

  if (confirmed) {
    isChangingRole.value = true
    try {
      await changeUserRole(props.user.id, UserRole.SYSTEM_ADMIN)
      emit('refresh')
    }
    catch {
      // Error shown via toast
    }
    finally {
      isChangingRole.value = false
      await restoreLostFocus()
    }
  }
}

const confirmDemote = async () => {
  const firstName = props.user.firstName || props.user.fullName || ''

  const confirmed = await modal.warning({
    title: t('admin.demoteToRegularUser'),
    content: t('admin.demoteConfirmContent', { name: firstName }),
    confirmText: t('admin.demote'),
    cancelText: t('common.cancel'),
  })

  if (confirmed) {
    isChangingRole.value = true
    try {
      await changeUserRole(props.user.id, UserRole.BASE_USER)
      emit('refresh')
    }
    catch {
      // Error shown via toast
    }
    finally {
      isChangingRole.value = false
      await restoreLostFocus()
    }
  }
}

const onEdit = () => {
  navigateTo(`/admin/users/${props.user.id}/edit`)
}

const dropdownItems = computed(() => {
  const items = [
    {
      label: t('admin.edit'),
      icon: 'i-lucide-edit-2',
      onSelect: onEdit,
    },
    {
      label: t('admin.revokeTokens'),
      icon: 'i-lucide-rotate-ccw-key',
      onSelect: confirmRevokeTokens,
    },
    {
      type: 'separator',
    },
    {
      label: t('admin.delete'),
      icon: 'i-lucide-trash-2',
      color: 'error',
      onSelect: confirmDeleteUser,
    },
  ]

  // Promote/demote items for role management
  if (props.user.globalRoleId == UserRole.BASE_USER) {
    items.unshift({
      label: t('admin.promoteToAdmin'),
      icon: 'i-lucide-arrow-up-circle',
      onSelect: confirmPromote,
    })
  }
  else if (props.user.globalRoleId == UserRole.SYSTEM_ADMIN && !isSameUser.value) {
    items.unshift({
      label: t('admin.demoteToUser'),
      icon: 'i-lucide-arrow-down-circle',
      onSelect: confirmDemote,
    })
  }

  return items
})
</script>
