<template>
  <div class="mx-auto w-full max-w-2xl py-6 sm:py-8">
    <UiCardHeader
      :title="$t('admin.editUser')"
      :subtitle="currentUser?.fullName || currentUser?.firstName"
      back-to="/admin/users"
      size="lg"
      class="mb-6"
    />

    <!-- An empty form would look like a user without a name -->
    <UiLoadingSpinner
      v-if="!currentUser"
      :text="$t('common.loading')"
      container-class="flex flex-col items-center py-8"
    />

    <div
      v-else
      class="space-y-4"
    >
      <AdminUserForm
        :submit-label="$t('admin.update')"
        :initial-data="initialData"
        :loading="isLoading"
        @submit="onSubmit"
        @cancel="goBack"
      />

      <!-- Apart from the form, because it is saved by confirming a link, not by Update -->
      <UCard>
        <div class="flex flex-wrap items-center justify-between gap-x-4 gap-y-3">
          <div class="min-w-0 flex-[1_1_14rem]">
            <h2 class="text-sm text-toned">
              {{ $t('admin.email') }}
            </h2>
            <p class="font-medium text-highlighted wrap-anywhere">
              {{ currentUser.email }}
            </p>
            <p
              v-if="currentUser.pendingEmail"
              class="mt-1 text-sm text-warning wrap-anywhere"
            >
              {{ $t('admin.pendingEmail', { email: currentUser.pendingEmail }) }}
            </p>
          </div>
          <UButton
            :label="$t('admin.changeEmail')"
            color="neutral"
            variant="soft"
            @click="isEmailModalOpen = true"
          />
        </div>
      </UCard>
    </div>

    <AdminChangeEmailModal
      v-model:open="isEmailModalOpen"
      :user-id="userId"
      :current-email="currentUser?.email || ''"
      :pending-email="currentUser?.pendingEmail"
      @success="reloadUser"
    />
  </div>
</template>

<script setup lang="ts">
import type { User } from '~/types/domain'

interface UserFormData {
  firstName: string
  lastName: string
  globalRoleId: number
}

const { t } = useI18n()
const route = useRoute()
const { goBack } = useSmartBack('/admin/users')
const userId = String(route.params.id)

const { fetchUser, updateUser, isLoading } = useUsers()

const currentUser = ref<User | null>(null)
const isEmailModalOpen = ref(false)

const initialData = computed<UserFormData>(() => ({
  firstName: currentUser.value?.firstName || '',
  lastName: currentUser.value?.lastName || '',
  globalRoleId: Number(currentUser.value?.globalRoleId) || UserRole.BASE_USER,
}))

async function onSubmit(formData: UserFormData) {
  try {
    const { globalRoleId, ...rest } = formData
    const updatedUser = await updateUser(userId, { ...rest, globalRole: globalRoleId })
    if (updatedUser) {
      navigateTo('/admin/users')
    }
  }
  catch (err: unknown) {
    console.error('Error updating user:', err)
  }
}

async function fetchCurrentUser() {
  if (!userId) return
  try {
    const user = await fetchUser(userId)
    currentUser.value = user ?? null
  }
  catch (error: unknown) {
    console.error('Failed to load user:', error)
    navigateTo('/admin/users')
  }
}

// Re-fetch after a successful email-change request so the pending
// verification badge becomes visible right away
async function reloadUser() {
  try {
    const user = await fetchUser(userId)
    currentUser.value = user ?? null
  }
  catch (error: unknown) {
    console.error('Failed to reload user:', error)
  }
}

onMounted(fetchCurrentUser)

useHead({
  title: computed(() => `${t('admin.editUser')} - ${currentUser.value?.firstName || ''}`),
})

definePageMeta({
  middleware: ['auth', 'admin'],
})
</script>
