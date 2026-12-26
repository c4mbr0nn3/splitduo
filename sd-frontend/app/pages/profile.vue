<template>
  <div class="mx-auto w-full max-w-2xl py-6 sm:py-8">
    <UiCardHeader
      size="lg"
      :title="$t('profile.title')"
      :subtitle="$t('profile.subtitle')"
      class="mb-6"
    />

    <div
      v-if="user"
      class="space-y-4"
    >
      <UCard>
        <!-- Focusable from code only, see restoreFormFocus -->
        <h2
          ref="personalInfoHeading"
          tabindex="-1"
          class="font-display text-xl font-semibold text-highlighted"
        >
          {{ $t('profile.personalInfo') }}
        </h2>

        <div class="mt-5 flex flex-wrap items-center gap-x-4 gap-y-4">
          <UserAvatar
            :user="user"
            size="3xl"
            class="shrink-0"
          />
          <div class="min-w-0 flex-[1_1_12rem]">
            <p class="text-lg font-semibold text-highlighted wrap-anywhere">
              {{ displayName }}
            </p>
            <p class="text-sm text-toned wrap-anywhere">
              {{ user.email }}
            </p>
            <p class="text-sm text-muted">
              {{ roleLabel }}
            </p>
          </div>
          <div class="flex flex-wrap gap-2">
            <UButton
              :label="$t('profile.avatar.upload')"
              icon="i-lucide-upload"
              color="neutral"
              variant="soft"
              :loading="isAvatarLoading"
              @click="triggerFileInput"
            />
            <UButton
              v-if="user.hasAvatar"
              :label="$t('profile.avatar.remove')"
              icon="i-lucide-trash-2"
              color="error"
              variant="ghost"
              :loading="isAvatarLoading"
              @click="confirmRemoveAvatar"
            />
          </div>
          <input
            ref="fileInput"
            type="file"
            accept="image/jpeg,image/png,image/webp"
            class="hidden"
            @change="onFileSelected"
          >
        </div>

        <UForm
          :state="personalForm"
          class="mt-5 space-y-5"
          @submit="savePersonalInfo"
        >
          <div class="grid grid-cols-1 gap-5 sm:grid-cols-2 sm:gap-4">
            <UFormField
              :label="$t('profile.firstName')"
              name="firstName"
              required
            >
              <UInput
                v-model="personalForm.firstName"
                required
                class="w-full"
                :disabled="isSavingPersonalInfo"
              />
            </UFormField>
            <UFormField
              :label="$t('profile.lastName')"
              name="lastName"
            >
              <UInput
                v-model="personalForm.lastName"
                class="w-full"
                :disabled="isSavingPersonalInfo"
              />
            </UFormField>
          </div>
          <div
            v-if="isPersonalInfoDirty || isSavingPersonalInfo"
            class="flex flex-col-reverse gap-3 sm:flex-row sm:justify-end"
          >
            <UButton
              :label="$t('common.cancel')"
              color="neutral"
              variant="ghost"
              size="lg"
              class="justify-center"
              :disabled="isSavingPersonalInfo"
              @click="resetPersonalInfo"
            />
            <UButton
              type="submit"
              size="lg"
              class="justify-center"
              :label="$t('profile.saveChanges')"
              :ui="WRAPPING_BUTTON"
              :loading="isSavingPersonalInfo"
              :disabled="isSavingPersonalInfo"
            />
          </div>
        </UForm>

        <dl class="mt-5 divide-y divide-default border-t border-default text-sm">
          <div class="flex flex-wrap items-center justify-between gap-x-4 gap-y-1 py-3">
            <dt class="text-toned">
              {{ $t('profile.memberSince') }}
            </dt>
            <dd class="text-highlighted">
              {{ formatDate(user.createdAt) }}
            </dd>
          </div>
          <div class="flex flex-wrap items-center justify-between gap-x-4 gap-y-1 pt-3">
            <dt class="text-toned">
              {{ $t('profile.userId') }}
            </dt>
            <dd class="flex min-w-0 items-center gap-1">
              <span class="min-w-0 font-mono text-xs text-highlighted wrap-anywhere">{{ user.id }}</span>
              <UTooltip
                :text="$t('profile.copyToClipboard')"
                :content="{ side: 'left' }"
              >
                <UButton
                  color="neutral"
                  variant="ghost"
                  size="sm"
                  square
                  class="shrink-0"
                  :icon="copied ? 'i-lucide-check' : 'i-lucide-copy'"
                  :aria-label="$t('profile.copyToClipboard')"
                  @click="copy(user.id)"
                />
              </UTooltip>
            </dd>
          </div>
        </dl>
      </UCard>

      <UCard>
        <h2 class="font-display text-xl font-semibold text-highlighted">
          {{ $t('profile.preferences') }}
        </h2>
        <div class="mt-2 divide-y divide-default">
          <UFormField
            orientation="horizontal"
            :label="$t('profile.theme')"
            :ui="SETTING_ROW"
          >
            <SettingsThemeSwitcher />
          </UFormField>
          <UFormField
            orientation="horizontal"
            :label="$t('profile.language')"
            :ui="SETTING_ROW"
          >
            <SettingsLanguageSwitcher />
          </UFormField>
        </div>
      </UCard>

      <SettingsNotificationSettings />

      <UCard>
        <h2 class="font-display text-xl font-semibold text-highlighted">
          {{ $t('profile.security') }}
        </h2>
        <div class="mt-2 divide-y divide-default">
          <div class="flex flex-wrap items-center justify-between gap-x-4 gap-y-3 py-4">
            <div class="min-w-0 flex-[1_1_9rem]">
              <h3 class="font-medium text-highlighted">
                {{ $t('profile.password') }}
              </h3>
              <p class="text-sm text-toned">
                {{ $t('profile.passwordDescription') }}
              </p>
            </div>
            <UButton
              :label="$t('profile.changePassword')"
              color="neutral"
              variant="soft"
              class="max-w-full"
              :ui="WRAPPING_BUTTON"
              @click="isPasswordModalOpen = true"
            />
          </div>
          <div class="flex flex-wrap items-center justify-between gap-x-4 gap-y-3 pt-4">
            <div class="min-w-0 flex-[1_1_9rem]">
              <h3 class="font-medium text-highlighted">
                {{ $t('profile.twoFactorAuth') }}
              </h3>
              <p
                class="text-sm"
                :class="user.twoFactorEnabled ? 'text-success' : 'text-toned'"
              >
                {{ user.twoFactorEnabled ? $t('profile.twoFactorEnabled') : $t('profile.twoFactorNotEnabled') }}
              </p>
            </div>
            <UButton
              :label="user.twoFactorEnabled ? $t('profile.twoFactorSettings') : $t('profile.setUp2FA')"
              color="neutral"
              variant="soft"
              class="max-w-full"
              :ui="WRAPPING_BUTTON"
              to="/settings/2fa/setup"
            />
          </div>
        </div>
      </UCard>
    </div>

    <UiEmptyState
      v-else
      icon="i-lucide-user"
      :title="$t('profile.unableToLoad')"
    >
      <template #action>
        <UButton
          color="neutral"
          variant="soft"
          :loading="isRefreshing"
          @click="refreshProfile"
        >
          {{ $t('profile.retry') }}
        </UButton>
      </template>
    </UiEmptyState>

    <ChangePasswordModal
      v-model:open="isPasswordModalOpen"
    />
  </div>
</template>

<script setup lang="ts">
import type { User } from '~/types/domain'
import { useClipboard } from '@vueuse/core'

const { t } = useI18n()

const { user, initialize, isGlobalAdmin } = useAuth()
const { copy, copied } = useClipboard()
const { uploadAvatar, deleteAvatar, isLoading: isAvatarLoading } = useUserAvatar()
const { updateCurrentUser } = useUsers()
const modal = useModal()

// Enlarged labels wrap instead of being cut
const WRAPPING_BUTTON = { label: 'text-clip whitespace-normal wrap-anywhere' }

// Name on the left, control on the right. Enlarged text moves the control to its own line.
const SETTING_ROW = {
  root: 'flex-wrap items-center gap-x-4 gap-y-2 py-3 last:pb-0',
  container: 'mt-0 w-48 max-w-full',
}

// ─── Identity ────────────────────────────────────────────────────

const displayName = computed(() => {
  const u = user.value
  if (!u) return ''
  return u.fullName?.trim() || `${u.firstName} ${u.lastName ?? ''}`.trim() || u.email
})

// globalRoleId may arrive as number or string from the backend (union in the DTO),
// so reuse the composable's canonical admin check instead of a local comparison.
const roleLabel = computed(() => isGlobalAdmin.value ? t('profile.roleAdmin') : t('profile.roleUser'))

const fileInput = ref<HTMLInputElement | null>(null)

const triggerFileInput = () => {
  fileInput.value?.click()
}

const onFileSelected = async (event: Event) => {
  const target = event.target as HTMLInputElement
  const file = target.files?.[0]
  if (!file) return
  try {
    await uploadAvatar(file)
    await initialize() // refresh user data (hasAvatar flag)
  }
  catch {
    // Error shown via toast by the composable
  }
  target.value = '' // reset input so the same file can be re-selected
}

const confirmRemoveAvatar = async () => {
  const confirmed = await modal.error({
    title: t('profile.avatar.removeConfirm'),
    content: t('profile.avatar.removeConfirmDescription'),
    confirmText: t('profile.avatar.remove'),
    cancelText: t('common.cancel'),
  })

  if (!confirmed) return

  try {
    await deleteAvatar()
    await initialize() // refresh user data (hasAvatar flag)
  }
  catch {
    // Error shown via toast by the composable
  }
  finally {
    await restoreLostFocus()
  }
}

// ─── Personal information ────────────────────────────────────────

interface PersonalInfoForm {
  firstName: string
  lastName: string
}

const personalForm = ref<PersonalInfoForm>({ firstName: '', lastName: '' })
const personalBaseline = ref<PersonalInfoForm>({ firstName: '', lastName: '' })

function syncPersonalInfo(u: User) {
  const next: PersonalInfoForm = {
    firstName: u.firstName,
    lastName: u.lastName ?? '',
  }
  personalForm.value = { ...next }
  personalBaseline.value = { ...next }
}

// Declared before the watcher below: with `immediate: true` the callback runs
// synchronously, so referencing this computed after the watch would hit its TDZ.
const isPersonalInfoDirty = computed(() =>
  personalForm.value.firstName !== personalBaseline.value.firstName
  || personalForm.value.lastName !== personalBaseline.value.lastName,
)

watch(user, (u) => {
  // External user updates (avatar upload, refresh) re-sync the form, but never
  // clobber it while the user has unsaved edits in progress.
  if (u && !isPersonalInfoDirty.value) syncPersonalInfo(u)
}, { immediate: true })

const isSavingPersonalInfo = ref(false)

const personalInfoHeading = useTemplateRef<HTMLElement>('personalInfoHeading')

// Save and Cancel disappear once nothing is left to save. The panel's heading takes the
// focus they lose: it is close by, and unlike a field it opens no keyboard on a phone.
const restoreFormFocus = async () => {
  await nextTick()
  const hasFocus = document.activeElement && document.activeElement !== document.body
  if (!hasFocus) personalInfoHeading.value?.focus()
}

const savePersonalInfo = async () => {
  if (isSavingPersonalInfo.value) return
  isSavingPersonalInfo.value = true
  try {
    const updated = await updateCurrentUser({
      firstName: personalForm.value.firstName,
      lastName: personalForm.value.lastName,
    })
    if (!updated) return
    await initialize() // refresh the global user + cookie
    // Re-sync both form and baseline from the server response: the backend
    // normalizes names (e.g. trims whitespace), so the submitted values may
    // differ from what was stored and would otherwise leave the form dirty.
    syncPersonalInfo(updated)
  }
  catch {
    // Error shown via toast by the composable
  }
  finally {
    isSavingPersonalInfo.value = false
    await restoreFormFocus()
  }
}

const resetPersonalInfo = async () => {
  personalForm.value = { ...personalBaseline.value }
  await restoreFormFocus()
}

// ─── Security ────────────────────────────────────────────────────

const isPasswordModalOpen = ref(false)

// ─── Error/retry state ───────────────────────────────────────────────────────

const isRefreshing = ref(false)

const refreshProfile = async () => {
  isRefreshing.value = true
  try {
    await initialize()
  }
  finally {
    isRefreshing.value = false
    await restoreLostFocus()
  }
}

useHead({
  title: computed(() => t('profile.title')),
})

definePageMeta({
  middleware: 'auth',
})
</script>
