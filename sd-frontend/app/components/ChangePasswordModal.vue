<script setup lang="ts">
const { t } = useI18n()
const props = defineProps<{
  open?: boolean
}>()

const emit = defineEmits<{
  'update:open': [value: boolean]
  'success': []
}>()

const isOpen = computed({
  get: () => props.open,
  set: value => emit('update:open', value),
})

const { showSuccess, showError } = useNotifications()
const { failureMessage } = useFailureMessage()
const api = useApi()

const isChangingPassword = ref(false)
const formError = ref('')
const currentPasswordInput = useTemplateRef('currentPasswordInput')

const passwordForm = ref({
  currentPassword: '',
  newPassword: '',
  confirmPassword: '',
})

const passwordValidationError = computed<string | undefined>(() => {
  if (!passwordForm.value.newPassword) return undefined

  const password = passwordForm.value.newPassword
  const errors: string[] = []

  if (password.length < 8) errors.push(t('auth.atLeast8Chars'))
  if (!/[A-Z]/.test(password)) errors.push(t('auth.oneUppercase'))
  if (!/[a-z]/.test(password)) errors.push(t('auth.oneLowercase'))
  if (!/[0-9]/.test(password)) errors.push(t('auth.oneDigit'))
  if (!/[!@#$%^&*()_+\-=[\]{}|;:,.<>?]/.test(password)) errors.push(t('auth.oneSpecialChar'))

  return errors.length > 0 ? t('auth.passwordMustContain', { errors: errors.join(', ') }) : undefined
})

const confirmPasswordError = computed<string | undefined>(() => {
  if (!passwordForm.value.confirmPassword) return undefined
  if (passwordForm.value.newPassword !== passwordForm.value.confirmPassword) {
    return t('auth.passwordsDoNotMatch')
  }
  return undefined
})

const isPasswordFormValid = computed(() => {
  return (
    passwordForm.value.currentPassword
    && passwordForm.value.newPassword
    && passwordForm.value.confirmPassword
    && !passwordValidationError.value
    && !confirmPasswordError.value
  )
})

const resetForm = () => {
  formError.value = ''
  passwordForm.value = {
    currentPassword: '',
    newPassword: '',
    confirmPassword: '',
  }
}

const closePasswordModal = () => {
  if (!isChangingPassword.value) {
    resetForm()
    isOpen.value = false
  }
}

const handlePasswordChange = async () => {
  if (!isPasswordFormValid.value || isChangingPassword.value) return

  isChangingPassword.value = true
  formError.value = ''

  try {
    await api.put('/users/me/password', {
      currentPassword: passwordForm.value.currentPassword,
      newPassword: passwordForm.value.newPassword,
      confirmPassword: passwordForm.value.confirmPassword,
    })

    showSuccess(t('changePassword.successMessage'))
    resetForm()
    isOpen.value = false
    emit('success')

    // Redirect to login after a brief delay (login is at home page)
    setTimeout(() => {
      const { logout } = useAuth()
      logout()
      navigateTo('/')
    }, 1500)
  }
  catch (error: unknown) {
    formError.value = failureMessage(error, backendMessage(error) ?? t('changePassword.failedMessage'))
    showError(formError.value)
    // The fields are disabled while the request runs, so they can only take focus afterwards
    isChangingPassword.value = false
    await nextTick()
    currentPasswordInput.value?.inputRef?.focus()
  }
  finally {
    isChangingPassword.value = false
  }
}
</script>

<template>
  <UModal
    v-model:open="isOpen"
    :title="$t('changePassword.title')"
    :description="$t('changePassword.subtitle')"
    :close="false"
    :dismissible="!isChangingPassword"
    @update:open="(value) => { if (!value) closePasswordModal() }"
  >
    <template #body>
      <!-- Not a live region: the toast shown with it is already announced -->
      <UAlert
        v-if="formError"
        color="error"
        variant="soft"
        icon="i-lucide-circle-alert"
        :title="formError"
        class="mb-5"
      />
      <UForm
        :state="passwordForm"
        class="w-full space-y-5"
        @submit.prevent="handlePasswordChange"
      >
        <UFormField
          :label="$t('changePassword.currentPassword')"
          name="currentPassword"
          required
        >
          <UInput
            ref="currentPasswordInput"
            v-model="passwordForm.currentPassword"
            type="password"
            :placeholder="$t('changePassword.enterCurrentPassword')"
            autocomplete="current-password"
            required
            class="w-full"
            :disabled="isChangingPassword"
          />
        </UFormField>

        <UFormField
          :label="$t('changePassword.newPassword')"
          name="newPassword"
          required
          :help="$t('changePassword.passwordRequirements')"
          :error="passwordValidationError"
        >
          <UInput
            v-model="passwordForm.newPassword"
            type="password"
            :placeholder="$t('changePassword.enterNewPassword')"
            autocomplete="new-password"
            required
            class="w-full"
            :disabled="isChangingPassword"
          />
        </UFormField>

        <UFormField
          :label="$t('changePassword.confirmNewPassword')"
          name="confirmPassword"
          required
          :error="confirmPasswordError"
        >
          <UInput
            v-model="passwordForm.confirmPassword"
            type="password"
            :placeholder="$t('changePassword.confirmNewPasswordPlaceholder')"
            autocomplete="new-password"
            required
            class="w-full"
            :disabled="isChangingPassword"
          />
        </UFormField>
      </UForm>

      <!-- Not in the footer slot: with enlarged text a fixed footer would leave no room
           for the fields on a phone -->
      <div class="mt-6 flex flex-wrap justify-end gap-3">
        <UButton
          color="neutral"
          variant="ghost"
          :disabled="isChangingPassword"
          @click="closePasswordModal"
        >
          {{ $t('changePassword.cancel') }}
        </UButton>
        <UButton
          :loading="isChangingPassword"
          :disabled="isChangingPassword || !isPasswordFormValid"
          @click="handlePasswordChange"
        >
          {{ $t('changePassword.changePassword') }}
        </UButton>
      </div>
    </template>
  </UModal>
</template>
