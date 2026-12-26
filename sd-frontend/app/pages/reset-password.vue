<script setup lang="ts">
const { t } = useI18n()
const route = useRoute()
const api = useApi()
const { showSuccess } = useNotifications()

const email = ref(typeof route.query.email === 'string' ? route.query.email : '')
const token = ref(typeof route.query.token === 'string' ? route.query.token : '')

const isValidating = ref(true)
const isTokenValid = ref(false)
const isResetting = ref(false)
const resetSuccess = ref(false)
const formError = ref('')

const passwordForm = ref({
  newPassword: '',
  confirmPassword: '',
})

const passwordValidationError = computed(() => {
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

const confirmPasswordError = computed(() => {
  if (!passwordForm.value.confirmPassword) return undefined
  if (passwordForm.value.newPassword !== passwordForm.value.confirmPassword) {
    return t('auth.passwordsDoNotMatch')
  }
  return undefined
})

const isPasswordFormValid = computed(() => {
  return (
    passwordForm.value.newPassword
    && passwordForm.value.confirmPassword
    && !passwordValidationError.value
    && !confirmPasswordError.value
  )
})

const pageTitle = computed(() => {
  if (isValidating.value) return t('auth.resetYourPassword')
  if (!isTokenValid.value) return t('auth.invalidOrExpiredLink')
  if (resetSuccess.value) return t('auth.passwordResetSuccessful')
  return t('auth.resetYourPassword')
})

const showsForm = computed(() => !isValidating.value && isTokenValid.value && !resetSuccess.value)

const validateToken = async () => {
  if (!email.value || !token.value) {
    isValidating.value = false
    isTokenValid.value = false
    return
  }

  try {
    await api.get('/auth/validate-reset-token', {
      email: email.value,
      token: token.value,
    })

    isTokenValid.value = true
  }
  catch {
    isTokenValid.value = false
  }
  finally {
    isValidating.value = false
  }
}

const handlePasswordReset = async () => {
  if (!isPasswordFormValid.value || isResetting.value) return

  isResetting.value = true
  formError.value = ''

  try {
    await api.post('/auth/reset-password', {
      email: email.value,
      token: token.value,
      newPassword: passwordForm.value.newPassword,
      confirmPassword: passwordForm.value.confirmPassword,
    })

    resetSuccess.value = true
    showSuccess(t('auth.passwordResetSuccessful'))

    // Redirect to login after 2 seconds
    setTimeout(() => {
      navigateTo('/')
    }, 2000)
  }
  catch {
    formError.value = t('auth.failedToResetPassword')
  }
  finally {
    isResetting.value = false
    void restoreLostFocus()
  }
}

onMounted(() => {
  validateToken()
})

useHead({
  title: computed(() => t('auth.resetPassword')),
})

definePageMeta({
  layout: 'auth',
})
</script>

<template>
  <AuthPage
    :title="pageTitle"
    :subtitle="showsForm ? $t('auth.createNewPassword') : null"
  >
    <!-- Validating Token -->
    <div
      v-if="isValidating"
      class="space-y-5"
    >
      <p
        role="status"
        class="text-sm text-muted"
      >
        {{ $t('auth.validatingResetToken') }}
      </p>
      <USkeleton class="h-11 w-full rounded-xl" />
      <USkeleton class="h-11 w-full rounded-xl" />
    </div>

    <!-- Invalid Token -->
    <div
      v-else-if="!isTokenValid"
      class="space-y-5"
    >
      <div
        role="alert"
        class="space-y-2"
      >
        <p class="text-highlighted">
          {{ $t('auth.resetLinkExpired') }}
        </p>
        <p class="text-sm text-muted">
          {{ $t('auth.resetLinkExpiry') }}
        </p>
      </div>
      <UButton
        to="/forgot-password"
        size="lg"
        block
        class="text-center"
        :label="$t('auth.requestNewLink')"
      />
    </div>

    <!-- Reset Success -->
    <div
      v-else-if="resetSuccess"
      role="alert"
      class="space-y-2"
    >
      <p class="text-highlighted">
        {{ $t('auth.passwordUpdated') }}
      </p>
      <p class="text-sm text-muted">
        {{ $t('auth.redirectingToLogin') }}
      </p>
    </div>

    <!-- Password Reset Form -->
    <template v-else>
      <UAlert
        v-if="formError"
        role="alert"
        color="error"
        variant="soft"
        icon="i-lucide-circle-alert"
        :title="formError"
        class="mb-5"
      />
      <UForm
        :state="passwordForm"
        class="space-y-5"
        @submit.prevent="handlePasswordReset"
      >
        <UFormField
          :label="$t('auth.newPassword')"
          name="newPassword"
          required
          :error="passwordValidationError"
          :help="$t('auth.passwordRequirements')"
        >
          <UInput
            v-model="passwordForm.newPassword"
            type="password"
            :placeholder="$t('auth.enterNewPassword')"
            autocomplete="new-password"
            required
            class="w-full"
            :disabled="isResetting"
          />
        </UFormField>

        <UFormField
          :label="$t('auth.confirmNewPassword')"
          name="confirmPassword"
          required
          :error="confirmPasswordError"
        >
          <UInput
            v-model="passwordForm.confirmPassword"
            type="password"
            :placeholder="$t('auth.confirmNewPasswordPlaceholder')"
            autocomplete="new-password"
            required
            class="w-full"
            :disabled="isResetting"
          />
        </UFormField>

        <UButton
          type="submit"
          size="lg"
          block
          :label="$t('auth.resetPassword')"
          :loading="isResetting"
          :disabled="isResetting || !isPasswordFormValid"
        />
      </UForm>
    </template>

    <template #footer>
      <UButton
        to="/"
        :label="$t('auth.backToLogin')"
        color="neutral"
        variant="ghost"
      />
    </template>
  </AuthPage>
</template>
