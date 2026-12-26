<template>
  <div class="py-6 sm:py-8">
    <UiCardHeader
      size="lg"
      :title="$t('admin.users')"
      :subtitle="$t('admin.subtitle')"
      back-to="/admin"
      class="mb-6"
    />

    <!-- Hidden after a failed load: zeros would be false -->
    <UCard
      v-if="!usersFailed"
      class="mb-6"
    >
      <!-- The column width is in rem, so enlarged text gets fewer columns -->
      <dl class="grid grid-cols-[repeat(auto-fit,minmax(min(5.5rem,100%),1fr))] gap-x-3 gap-y-4 sm:flex sm:gap-x-16">
        <div
          v-for="stat in userStats"
          :key="stat.label"
        >
          <dt class="text-sm text-toned">
            {{ stat.label }}
          </dt>
          <dd class="mt-1 font-display text-2xl font-semibold tracking-tight text-highlighted sm:text-3xl">
            <USkeleton
              v-if="showSkeleton"
              class="h-8 w-12 sm:h-9"
            />
            <template v-else>
              {{ stat.value }}
            </template>
          </dd>
        </div>
      </dl>
    </UCard>

    <div class="mb-4 flex items-center gap-2">
      <UInput
        v-model="searchInput"
        icon="i-lucide-search"
        :placeholder="$t('admin.search')"
        :aria-label="$t('admin.search')"
        class="w-full sm:w-64 md:w-80"
      />
      <UButton
        icon="i-lucide-refresh-cw"
        color="neutral"
        variant="ghost"
        square
        :aria-label="$t('common.refresh')"
        :loading="isLoading"
        @click="refreshUsers"
      />
    </div>

    <UiEmptyState
      v-if="usersFailed"
      icon="i-lucide-circle-alert"
      :title="$t('toasts.users.loadFailed')"
    >
      <template #action>
        <UButton
          color="neutral"
          variant="soft"
          :label="$t('common.retry')"
          @click="retryUsers"
        />
      </template>
    </UiEmptyState>

    <!-- Rows run edge to edge, so the panel has no padding of its own -->
    <UCard
      v-else-if="showSkeleton || filteredUsers.length > 0"
      :ui="{ body: 'p-0 sm:p-0' }"
    >
      <div
        v-if="showSkeleton"
        role="status"
        class="divide-y divide-default"
      >
        <span class="sr-only">{{ $t('common.loading') }}</span>
        <AdminUserCardSkeleton
          v-for="i in 6"
          :key="i"
        />
      </div>
      <ul
        v-else
        class="divide-y divide-default"
      >
        <li
          v-for="user in filteredUsers"
          :key="user.id"
        >
          <AdminUserCard
            :user="user"
            :is-deleting="isDeleting && userToDelete?.id === user.id"
            @edit="navigateToEdit"
            @revoke-tokens="(user: User) => revokeTokens(user)"
            @delete="(user: User) => handleDeleteUser(user)"
            @refresh="refreshUsers"
          />
        </li>
      </ul>
    </UCard>

    <UiEmptyState
      v-else
      icon="i-lucide-users"
      :title="$t('admin.noUsersFound')"
      :subtitle="$t('admin.noUsersSubtitle')"
    />

    <section
      v-if="pendingUsers.length || pendingFailed"
      class="mt-8"
    >
      <h2 class="font-display text-xl font-semibold text-highlighted">
        {{ $t('admin.pendingInvitations') }}
      </h2>
      <div
        v-if="pendingFailed"
        class="mt-2 flex flex-wrap items-center gap-x-4 gap-y-2"
      >
        <p class="text-sm text-toned">
          {{ $t('toasts.invitations.pendingLoadFailed') }}
        </p>
        <UButton
          color="neutral"
          variant="soft"
          size="sm"
          :label="$t('common.retry')"
          @click="retryPending"
        />
      </div>
      <template v-else>
        <p class="mt-1 text-sm text-toned">
          {{ $t('admin.pendingInvitationsSubtitle') }}
        </p>
        <UCard
          class="mt-3"
          :ui="{ body: 'p-0 sm:p-0' }"
        >
          <ul class="divide-y divide-default">
            <li
              v-for="pending in pendingUsers"
              :key="pending.email"
            >
              <AdminPendingUserCard :pending="pending as PendingUser" />
            </li>
          </ul>
        </UCard>
      </template>
    </section>
  </div>
</template>

<script setup lang="ts">
import type { User, PendingUser } from '~/types/domain'

const { t } = useI18n()

definePageMeta({
  middleware: ['auth', 'admin'],
  layout: 'default',
})

const {
  users,
  isLoading,
  fetchUsers,
  deleteUser,
  revokeUserTokens,
} = useUsers()

const { pendingUsers, fetchPendingInvitations } = useInvitations()

// Search functionality
const { searchInput, debouncedSearchQuery } = useDebounceSearch()

// State
const showSkeleton = ref(true)
const userToDelete = ref<User | null>(null)
const isDeleting = ref(false)
const lastUsersLoadFailed = ref(false)
const pendingFailed = ref(false)

// Computed
// A failed refresh keeps the list that is already there
const usersFailed = computed(() => lastUsersLoadFailed.value && users.value.length === 0)

const filteredUsers = computed(() => {
  if (!debouncedSearchQuery.value) return users.value

  const query = debouncedSearchQuery.value.toLowerCase()
  return users.value.filter((user) => {
    return (
      user.firstName.toLowerCase().includes(query)
      || (user.lastName && user.lastName.toLowerCase().includes(query))
      || user.email.toLowerCase().includes(query)
    )
  })
})

const adminUsers = computed(() => {
  return users.value.filter(user => user.globalRoleId == 2)
})

const regularUsers = computed(() => {
  return users.value.filter(user => user.globalRoleId != 2)
})

const userStats = computed(() => [
  { label: t('admin.totalUsers'), value: users.value.length },
  { label: t('admin.adminUsers'), value: adminUsers.value.length },
  { label: t('admin.regularUsers'), value: regularUsers.value.length },
])

// Methods
const refreshUsers = async () => {
  try {
    await fetchUsers()
    lastUsersLoadFailed.value = false
  }
  catch (error: unknown) {
    lastUsersLoadFailed.value = true
    console.error('Failed to refresh users:', error)
  }
}

const loadPending = async () => {
  try {
    await fetchPendingInvitations()
    pendingFailed.value = false
  }
  catch {
    // Error shown via toast
    pendingFailed.value = true
  }
}

const retryUsers = async () => {
  await refreshUsers()
  await restoreLostFocus()
}

const retryPending = async () => {
  await loadPending()
  await restoreLostFocus()
}

const navigateToEdit = () => {
  // The AdminUserCard navigates directly; this is a fallback
}

const revokeTokens = async (user: User) => {
  try {
    await revokeUserTokens(user.id)
  }
  catch (error: unknown) {
    console.error('Failed to revoke tokens:', error)
  }
}

const handleDeleteUser = async (user: User) => {
  userToDelete.value = user
  isDeleting.value = true
  try {
    await deleteUser(user.id)
    userToDelete.value = null
  }
  catch (error: unknown) {
    console.error('Failed to delete user:', error)
  }
  finally {
    isDeleting.value = false
    await restoreLostFocus()
  }
}

// Load users on mount
onMounted(async () => {
  try {
    await withMinDuration(async () => {
      await Promise.all([refreshUsers(), loadPending()])
    })
  }
  finally {
    showSkeleton.value = false
  }
})

useHead({
  title: computed(() => t('admin.userManagement')),
})
</script>
