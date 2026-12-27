<template>
  <div class="py-6 sm:py-8">
    <div class="mb-6 flex flex-wrap items-start gap-x-4 gap-y-5">
      <UiCardHeader
        class="min-w-full sm:min-w-0"
        size="lg"
        :title="$t('groups.membersTitle')"
        :subtitle="subtitle"
        :back-to="`/groups/${groupId}`"
      />
      <!-- On phones the buttons come before the list, full width. Enlarged labels wrap instead of being cut. -->
      <div
        v-if="!pageLoading && canManage"
        class="flex w-full flex-wrap gap-2 sm:w-auto sm:flex-row-reverse"
      >
        <UButton
          :to="`/groups/${groupId}/invite`"
          icon="i-lucide-user-plus"
          size="lg"
          :label="$t('groups.inviteUser')"
          class="min-w-0 flex-auto justify-center"
        />
        <UButton
          v-if="group?.useAliases"
          icon="i-lucide-plus"
          size="lg"
          :label="$t('members.createAlias')"
          color="neutral"
          variant="soft"
          class="min-w-0 flex-auto justify-center"
          @click="openCreateModal"
        />
      </div>
    </div>

    <UCard
      v-if="pageLoading"
      :ui="{ body: 'p-0 sm:p-0' }"
    >
      <p
        class="sr-only"
        role="status"
      >
        {{ $t('groups.loadingMembers') }}
      </p>
      <div class="divide-y divide-default">
        <div
          v-for="i in 3"
          :key="i"
          class="flex min-h-16 items-center gap-3 px-4 py-2.5 sm:px-6"
        >
          <USkeleton class="size-9 shrink-0 rounded-full" />
          <div class="min-w-0 flex-1 space-y-2">
            <USkeleton class="h-4 w-32 max-w-full" />
            <USkeleton class="h-3.5 w-48 max-w-full" />
          </div>
        </div>
      </div>
    </UCard>

    <!-- A group always has at least one member, so an empty list means the request failed -->
    <UiEmptyState
      v-else-if="loadError || !members.length"
      icon="i-lucide-users"
      :title="$t('groups.unableToLoadMembers')"
    >
      <template #action>
        <UButton
          color="neutral"
          variant="soft"
          @click="retryLoad"
        >
          {{ $t('groups.retry') }}
        </UButton>
      </template>
    </UiEmptyState>

    <component
      :is="activeComponent"
      v-else
      :members="members"
      :aliases="aliases"
      :group="group"
      :is-group-admin="canManage"
      :current-user-id="user?.id"
      :group-id="groupId"
      :alias-loading="aliasLoading"
      :pending-invitations="pendingInvitations"
      :invitation-loading="invitationLoading"
      :is-loading="isLoading"
      :is-finalizing="isFinalizing"
      @resend="onResend"
      @revoke="onRevoke"
      @rename="openRenameModal"
      @delete="onDelete"
      @assign="onAssignMember"
      @remove="onRemoveMember"
      @finalize="onFinalize"
      @refresh="loadGroupMembers"
    />

    <!-- Create alias modal -->
    <UModal
      v-if="group?.useAliases"
      v-model:open="isCreateModalOpen"
      :title="$t('members.createAlias')"
      :close="false"
      :dismissible="!aliasLoading"
    >
      <template #body>
        <UForm
          :state="createForm"
          class="space-y-4"
          @submit="onCreate"
        >
          <UFormField
            :label="$t('groups.aliasName')"
            name="name"
            required
          >
            <UInput
              v-model="createForm.name"
              :placeholder="$t('groups.aliasNamePlaceholder')"
              required
              class="w-full"
            />
          </UFormField>
        </UForm>
      </template>
      <template #footer>
        <div class="flex w-full flex-wrap gap-3">
          <UButton
            color="neutral"
            variant="ghost"
            class="ml-auto"
            :disabled="aliasLoading"
            @click="isCreateModalOpen = false"
          >
            {{ $t('common.cancel') }}
          </UButton>
          <UButton
            :loading="aliasLoading"
            :disabled="!createForm.name || aliasLoading"
            @click="onCreate"
          >
            {{ $t('members.createAlias') }}
          </UButton>
        </div>
      </template>
    </UModal>

    <!-- Rename alias modal -->
    <UModal
      v-if="group?.useAliases"
      v-model:open="isRenameModalOpen"
      :title="$t('members.renameAlias')"
      :close="false"
      :content="{ onCloseAutoFocus: returnFocusToMenu }"
      :dismissible="!aliasLoading"
    >
      <template #body>
        <UForm
          :state="renameForm"
          class="space-y-4"
          @submit="onRename"
        >
          <UFormField
            :label="$t('groups.aliasName')"
            name="name"
            required
          >
            <UInput
              v-model="renameForm.name"
              :placeholder="$t('groups.enterAliasName')"
              required
              class="w-full"
            />
          </UFormField>
        </UForm>
      </template>
      <template #footer>
        <div class="flex w-full flex-wrap gap-3">
          <UButton
            color="neutral"
            variant="ghost"
            class="ml-auto"
            :disabled="aliasLoading"
            @click="isRenameModalOpen = false"
          >
            {{ $t('common.cancel') }}
          </UButton>
          <UButton
            :loading="aliasLoading"
            :disabled="!renameForm.name || aliasLoading"
            @click="onRename"
          >
            {{ $t('common.save') }}
          </UButton>
        </div>
      </template>
    </UModal>
  </div>
</template>

<script setup lang="ts">
import type { Invitation, Alias } from '~/types/domain'

interface MemberWithRole {
  id: string
  email: string
  firstName: string
  lastName?: string | null
  hasAvatar?: boolean
  role: string
  personSlot?: number | string | null
}

const { t } = useI18n()
const route = useRoute()
const groupId = String(route.params.id)

const { user } = useAuth()
const { currentGroup, fetchGroup, fetchGroupMembers, isLoading } = useGroups()
const {
  aliases,
  isLoading: aliasLoading,
  fetchAliases,
  createAlias,
  updateAlias,
  deleteAlias,
  assignMember,
  removeMember,
  finalizeAliasSetup,
} = useAliases()
const { fetchGroupInvitations, resendInvitation, revokeInvitation, isLoading: invitationLoading } = useInvitations()

const NormalMembersList = defineAsyncComponent(() => import('~/components/groups/members/NormalMembersList.vue'))
const AliasMembersList = defineAsyncComponent(() => import('~/components/groups/members/AliasMembersList.vue'))

const group = computed(() => currentGroup.value)
const members = ref<MemberWithRole[]>([])
const pendingInvitations = ref<Invitation[]>([])
const pageLoading = ref(true)
const loadError = ref(false)
const isFinalizing = ref(false)

const isGroupAdmin = computed(() => {
  return members.value.some(m => m.id === user.value?.id && m.role === 'admin')
})

const { canWrite } = useGroupAccess(groupId)
const { registerPeople } = useGroupPeople(groupId)
// Subgroups also list members whose account was deleted, which the member list leaves out
watch([members, aliases], () => registerPeople([
  ...aliases.value.flatMap(alias => alias.members ?? []),
  ...members.value,
]))
// Admin controls are all writes, so an archived group offers none of them.
const canManage = computed(() => isGroupAdmin.value && canWrite.value)

const activeComponent = computed(() => {
  return group.value?.useAliases ? AliasMembersList : NormalMembersList
})

const subtitle = computed(() => {
  if (!group.value?.name || !members.value.length) return group.value?.name
  const count = members.value.length
  return `${group.value.name} · ${t('groups.memberCount', { count }, count)}`
})

const onResend = async (invitation: Invitation) => {
  try {
    const updated = await resendInvitation(groupId, invitation.id)
    const index = pendingInvitations.value.findIndex(i => i.id === invitation.id)
    if (index !== -1 && updated) {
      pendingInvitations.value[index] = updated
    }
  }
  catch {
    // Error shown via toast
  }
}

const modal = useModal()

const onRevoke = async (invitation: Invitation) => {
  const confirmed = await modal.warning({
    title: t('groups.revokeInvitation'),
    subtitle: t('groups.revokeInvitationSubtitle'),
    content: t('groups.revokeInvitationContent', { email: invitation.email }),
    confirmText: t('groups.revoke'),
    cancelText: t('common.cancel'),
  })

  if (!confirmed) return

  try {
    await revokeInvitation(groupId, invitation.id)
    pendingInvitations.value = pendingInvitations.value.filter(i => i.id !== invitation.id)
  }
  catch {
    // Error shown via toast
  }
  finally {
    await restoreLostFocus()
  }
}

const loadGroupMembers = async () => {
  try {
    const data = await fetchGroupMembers(groupId)
    if (data) {
      members.value = data.map((item) => {
        return {
          id: item.user?.id || '',
          email: item.user?.email || '',
          firstName: item.user?.firstName || '',
          lastName: item.user?.lastName,
          hasAvatar: item.user?.hasAvatar ?? false,
          role: item.role || 'member',
          personSlot: item.personSlot,
        }
      })
    }
    else {
      members.value = []
    }
  }
  catch (error: unknown) {
    console.error('Failed to load group members:', error)
    members.value = []
  }
}

const loadInvitations = async () => {
  try {
    const data = await fetchGroupInvitations(groupId)
    pendingInvitations.value = data || []
  }
  catch {
    pendingInvitations.value = []
  }
}

const refreshAliasesAndMembers = async () => {
  await Promise.all([
    fetchGroup(groupId),
    fetchAliases(groupId),
    loadGroupMembers(),
  ])
}

const retryLoad = async () => {
  loadError.value = false
  pageLoading.value = true
  try {
    await Promise.all([
      fetchGroup(groupId),
      loadGroupMembers(),
    ])
    if (group.value?.useAliases) {
      await fetchAliases(groupId)
    }
    if (isGroupAdmin.value) {
      await loadInvitations()
    }
  }
  catch {
    loadError.value = true
  }
  finally {
    pageLoading.value = false
    await restoreLostFocus()
  }
}

onMounted(async () => {
  if (groupId) {
    try {
      await Promise.all([
        fetchGroup(groupId),
        loadGroupMembers(),
      ])
      // Load aliases for alias-mode groups
      if (group.value?.useAliases) {
        await fetchAliases(groupId)
      }
      // Load invitations after members so we know if current user is admin
      if (isGroupAdmin.value) {
        await loadInvitations()
      }
    }
    catch {
      loadError.value = true
    }
    finally {
      pageLoading.value = false
    }
  }
})

const onFinalize = async () => {
  isFinalizing.value = true
  try {
    await finalizeAliasSetup(groupId)
    await refreshAliasesAndMembers()
  }
  catch {
    // Error shown via toast
  }
  finally {
    isFinalizing.value = false
    await restoreLostFocus()
  }
}

const isCreateModalOpen = ref(false)
const createForm = ref<{ name: string }>({ name: '' })

const openCreateModal = () => {
  createForm.value.name = ''
  isCreateModalOpen.value = true
}

const onCreate = async () => {
  if (!createForm.value.name) return

  try {
    await createAlias(groupId, { name: createForm.value.name })
    isCreateModalOpen.value = false
    createForm.value.name = ''
    await refreshAliasesAndMembers()
  }
  catch {
    // Error shown via toast
  }
}

const isRenameModalOpen = ref(false)
const renameForm = ref<{ name: string }>({ name: '' })
const activeAlias = ref<Alias | null>(null)

// The dialog opens from a menu item that is gone by the time it closes, so focus
// goes back to the button that opened the menu (the menu is labelled by it).
let renameMenuButton: HTMLElement | null = null

const returnFocusToMenu = (event: Event) => {
  if (!renameMenuButton?.isConnected) return
  event.preventDefault()
  renameMenuButton.focus()
}

const openRenameModal = (alias: Alias) => {
  const menuButtonId = document.activeElement?.closest('[role="menu"]')?.getAttribute('aria-labelledby')
  renameMenuButton = menuButtonId ? document.getElementById(menuButtonId) : null
  activeAlias.value = alias
  renameForm.value.name = alias.name
  isRenameModalOpen.value = true
}

const onRename = async () => {
  if (!activeAlias.value || !renameForm.value.name) return

  try {
    await updateAlias(activeAlias.value.id, { name: renameForm.value.name })
    isRenameModalOpen.value = false
    activeAlias.value = null
    renameForm.value.name = ''
    await refreshAliasesAndMembers()
  }
  catch {
    // Error shown via toast
  }
}

const onDelete = async (alias: Alias) => {
  const confirmed = await modal.error({
    title: t('members.deleteAlias'),
    subtitle: t('groups.deleteAliasConfirm'),
    content: t('groups.deleteAliasContent', { name: alias.name }),
    confirmText: t('members.deleteAliasButton'),
    cancelText: t('common.cancel'),
  })

  if (!confirmed) return

  try {
    await deleteAlias(alias.id)
    await refreshAliasesAndMembers()
  }
  catch {
    // Error shown via toast
  }
  finally {
    await restoreLostFocus()
  }
}

const onAssignMember = async (alias: Alias, userId: string) => {
  if (!userId) return

  try {
    await assignMember(alias.id, { userId })
    await refreshAliasesAndMembers()
  }
  catch {
    // Error shown via toast
  }
  finally {
    await restoreLostFocus()
  }
}

const onRemoveMember = async (alias: Alias, userId: string) => {
  const confirmed = await modal.warning({
    title: t('groups.removeMember'),
    subtitle: t('groups.removeMemberConfirm'),
    content: t('groups.removeMemberContent'),
    confirmText: t('groups.remove'),
    cancelText: t('common.cancel'),
  })

  if (!confirmed) return

  try {
    await removeMember(alias.id, userId)
    await refreshAliasesAndMembers()
  }
  catch {
    // Error shown via toast
  }
  finally {
    await restoreLostFocus()
  }
}

useHead({
  title: computed(() => `${t('groups.membersTitle')} - ${group.value?.name || t('groups.title')}`),
})

definePageMeta({
  middleware: 'auth',
})
</script>
