<script setup lang="ts">
const { t } = useI18n()
const route = useRoute()
const api = useApi()
const { showSuccess } = useNotifications()
const { failureMessage } = useFailureMessage()

const email = ref(typeof route.query.email === 'string' ? route.query.email : '')
const token = ref(typeof route.query.token === 'string' ? route.query.token : '')

const linkState = ref<'checking' | 'valid' | 'invalid' | 'incomplete' | 'notChecked'>('checking')
const linkProblem = ref('')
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
  if (linkState.value === 'invalid') return t('auth.invalidOrExpiredLink')
  if (linkState.value === 'incomplete') return t('auth.linkIncomplete')
  if (linkState.value === 'notChecked') return t('auth.linkNotChecked')
  if (resetSuccess.value) return t('auth.passwordResetSuccessful')
  return t('auth.resetYourPassword')
})

const showsForm = computed(() => linkState.value === 'valid' && !resetSuccess.value)

const validateToken = async () => {
  if (!email.value || !token.value) {
    linkState.value = 'incomplete'
    linkProblem.value = t('auth.linkIncompleteHelp')
    return
  }

  linkState.value = 'checking'
  try {
    await api.get('/auth/validate-reset-token', {
      email: email.value,
      token: token.value,
    })
    linkState.value = 'valid'
  }
  catch (error: unknown) {
    linkState.value = apiFailure(error) === 'refused' ? 'invalid' : 'notChecked'
    linkProblem.value = failureMessage(error, '')
  }
}

const retryLinkCheck = async () => {
  await validateToken()
  await restoreLostFocus()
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
  catch (error: unknown) {
    // The backend explains only one refusal here: the link expired while the form was open
    if (apiFailure(error) === 'refused' && backendMessage(error)) linkState.value = 'invalid'
    else formError.value = failureMessage(error, t('auth.failedToResetPassword'))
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
      v-if="linkState === 'checking'"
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

    <AuthLinkProblem
      v-else-if="linkState === 'incomplete' || linkState === 'notChecked'"
      :message="linkProblem"
      :retryable="linkState === 'notChecked'"
      @retry="retryLinkCheck"
    />

    <!-- Invalid Token -->
    <div
      v-else-if="linkState === 'invalid'"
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
