<script setup lang="ts">
import type { ValidateInvitationResponse } from '~/types/domain'

const { t, locale } = useI18n()
const route = useRoute()
const { validateInvitationToken, acceptInvitation } = useInvitations()
const { user } = useAuth()

const token = ref(typeof route.query.token === 'string' ? route.query.token : '')

const isValidating = ref(true)
const isTokenValid = ref(false)
const invitationData = ref<ValidateInvitationResponse | null>(null)
const isSubmitting = ref(false)
const acceptSuccess = ref(false)
const formError = ref('')

const form = ref({
  firstName: '',
  lastName: '',
  password: '',
  confirmPassword: '',
})

const passwordRules = computed(() => {
  const password = form.value.password
  if (!password) return null
  return {
    length: password.length >= 8,
    uppercase: /[A-Z]/.test(password),
    lowercase: /[a-z]/.test(password),
    digit: /[0-9]/.test(password),
    special: /[!@#$%^&*()_+\-=[\]{}|;:,.<>?]/.test(password),
  }
})

const passwordChecklist = computed(() => {
  const rules = passwordRules.value
  if (!rules) return []
  return [
    { label: t('auth.atLeast8Chars'), met: rules.length },
    { label: t('auth.oneUppercase'), met: rules.uppercase },
    { label: t('auth.oneLowercase'), met: rules.lowercase },
    { label: t('auth.oneDigit'), met: rules.digit },
    { label: t('auth.oneSpecialChar'), met: rules.special },
  ]
})

const passwordValidationError = computed(() => {
  if (!form.value.password) return undefined
  const rules = passwordRules.value
  if (!rules) return undefined
  const errors = []
  if (!rules.length) errors.push(t('auth.atLeast8Chars'))
  if (!rules.uppercase) errors.push(t('auth.oneUppercase'))
  if (!rules.lowercase) errors.push(t('auth.oneLowercase'))
  if (!rules.digit) errors.push(t('auth.oneDigit'))
  if (!rules.special) errors.push(t('auth.oneSpecialChar'))
  return errors.length > 0 ? t('auth.passwordMustContain', { errors: errors.join(', ') }) : undefined
})

const confirmPasswordError = computed(() => {
  if (!form.value.confirmPassword) return undefined
  if (form.value.password !== form.value.confirmPassword) {
    return t('auth.passwordsDoNotMatch')
  }
  return undefined
})

const isFormValid = computed(() => {
  return (
    form.value.firstName.trim()
    && form.value.lastName.trim()
    && form.value.password
    && form.value.confirmPassword
    && !passwordValidationError.value
    && !confirmPasswordError.value
  )
})

const pageTitle = computed(() => {
  if (isValidating.value) return t('auth.createYourAccount')
  if (!isTokenValid.value) return t('auth.invalidOrExpiredInvitation')
  if (acceptSuccess.value) return t('auth.accountCreated')
  return invitationData.value
    ? t('auth.joinGroupOnSplitDuo', { groupName: invitationData.value.groupName })
    : t('auth.createYourAccount')
})

const showsForm = computed(() => !isValidating.value && isTokenValid.value && !acceptSuccess.value)

const validateToken = async () => {
  if (!token.value) {
    isValidating.value = false
    isTokenValid.value = false
    return
  }

  try {
    const data = await validateInvitationToken(token.value)
    invitationData.value = data ?? null
    isTokenValid.value = true
  }
  catch {
    isTokenValid.value = false
  }
  finally {
    isValidating.value = false
  }
}

const handleSubmit = async () => {
  if (!isFormValid.value || isSubmitting.value) return

  isSubmitting.value = true
  formError.value = ''

  try {
    await acceptInvitation({
      token: token.value,
      firstName: form.value.firstName,
      lastName: form.value.lastName,
      password: form.value.password,
      confirmPassword: form.value.confirmPassword,
      uiLanguage: locale.value,
    })

    // The account exists but is not authenticated yet, so push endpoints are
    // out of reach — carry the group name across the login that follows so the
    // dashboard can prompt then.
    markPushOptInPending(invitationData.value?.groupName ?? '')

    acceptSuccess.value = true

    setTimeout(() => {
      navigateTo('/')
    }, 2000)
  }
  catch {
    formError.value = t('toasts.invitations.accountCreateFailed')
  }
  finally {
    isSubmitting.value = false
    void restoreLostFocus()
  }
}

onMounted(() => {
  validateToken()
})

useHead({
  title: computed(() => t('auth.createAccount')),
})

definePageMeta({
  layout: 'auth',
})
</script>

<template>
  <AuthPage
    :title="pageTitle"
    :subtitle="showsForm && invitationData ? $t('auth.createYourAccount') : null"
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
        {{ $t('auth.validatingInvitation') }}
      </p>
      <USkeleton
        v-for="field in 3"
        :key="field"
        class="h-11 w-full rounded-xl"
      />
    </div>

    <!-- Invalid Token -->
    <div
      v-else-if="!isTokenValid"
      role="alert"
      class="space-y-2"
    >
      <p class="text-highlighted">
        {{ $t('auth.invitationLinkExpired') }}
      </p>
      <p class="text-sm text-muted">
        {{ $t('auth.askAdminNewInvitation') }}
      </p>
    </div>

    <!-- Success -->
    <div
      v-else-if="acceptSuccess"
      role="alert"
      class="space-y-2"
    >
      <p class="text-highlighted">
        {{ $t('auth.accountCreatedSuccess') }}
      </p>
      <!-- Someone still signed in to another account lands on its dashboard instead -->
      <p
        v-if="!user"
        class="text-sm text-muted"
      >
        {{ $t('auth.redirectingToLogin') }}
      </p>
    </div>

    <!-- Registration Form -->
    <template v-else>
      <UAlert
        v-if="user && invitationData"
        color="neutral"
        variant="soft"
        icon="i-lucide-info"
        :title="$t('auth.invitationOtherAccount', { current: user.email, invited: invitationData.email })"
        class="mb-5"
        :ui="{ title: 'wrap-anywhere' }"
      />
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
        :state="form"
        class="space-y-5"
        @submit.prevent="handleSubmit"
      >
        <!-- Plain text rather than a disabled field, which would cut a long address -->
        <dl>
          <dt class="text-sm font-medium text-highlighted">
            {{ $t('auth.email') }}
          </dt>
          <dd class="mt-1 wrap-anywhere text-highlighted">
            {{ invitationData?.email }}
          </dd>
        </dl>
        <!-- Never sent: it tells password managers which account the new password belongs to -->
        <input
          type="text"
          autocomplete="username"
          :value="invitationData?.email"
          readonly
          hidden
        >

        <UFormField
          :label="$t('auth.firstName')"
          name="firstName"
          required
        >
          <UInput
            v-model="form.firstName"
            :placeholder="$t('auth.enterFirstName')"
            required
            class="w-full"
            :disabled="isSubmitting"
          />
        </UFormField>

        <UFormField
          :label="$t('auth.lastName')"
          name="lastName"
          required
        >
          <UInput
            v-model="form.lastName"
            :placeholder="$t('auth.enterLastName')"
            required
            class="w-full"
            :disabled="isSubmitting"
          />
        </UFormField>

        <UFormField
          :label="$t('auth.password')"
          name="password"
          required
          :error="passwordValidationError"
          :help="$t('auth.passwordRequirements')"
        >
          <UInput
            v-model="form.password"
            type="password"
            :placeholder="$t('auth.createPassword')"
            autocomplete="new-password"
            required
            class="w-full"
            :disabled="isSubmitting"
          />
          <!-- In the error slot because an error hides the help text, and the list matters most while a rule is still unmet -->
          <template
            v-if="passwordChecklist.length"
            #error
          >
            <ul class="space-y-1 text-sm">
              <li
                v-for="rule in passwordChecklist"
                :key="rule.label"
                :class="rule.met ? 'text-success' : 'text-muted'"
              >
                {{ rule.met ? '\u2713' : '\u2022' }} {{ rule.label }}
              </li>
            </ul>
          </template>
        </UFormField>

        <UFormField
          :label="$t('auth.confirmPassword')"
          name="confirmPassword"
          required
          :error="confirmPasswordError"
        >
          <UInput
            v-model="form.confirmPassword"
            type="password"
            :placeholder="$t('auth.confirmYourPassword')"
            autocomplete="new-password"
            required
            class="w-full"
            :disabled="isSubmitting"
          />
        </UFormField>

        <UButton
          type="submit"
          size="lg"
          block
          :label="$t('auth.createAccount')"
          :loading="isSubmitting"
          :disabled="isSubmitting || !isFormValid"
        />
      </UForm>
    </template>

    <template #footer>
      <UButton
        to="/"
        :label="user ? $t('nav.dashboard') : showsForm ? $t('auth.alreadyHaveAccount') : $t('auth.goToLogin')"
        color="neutral"
        variant="ghost"
      />
    </template>
  </AuthPage>
</template>
