<script setup lang="ts">
const { t } = useI18n()
const api = useApi()
const { showSuccess } = useNotifications()
const { failureMessage } = useFailureMessage()

const isSubmitting = ref(false)
const emailSent = ref(false)
const formError = ref('')

const form = ref({
  email: '',
})

const emailError = computed(() => {
  if (!form.value.email) return undefined
  const emailRegex = /^[^\s@]+@[^\s@]+\.[^\s@]+$/
  return !emailRegex.test(form.value.email) ? t('auth.validEmailRequired') : undefined
})

const isFormValid = computed(() => {
  return form.value.email && !emailError.value
})

const handleSubmit = async () => {
  if (!isFormValid.value || isSubmitting.value) return

  isSubmitting.value = true
  formError.value = ''

  try {
    await api.post('/auth/forgot-password', {
      email: form.value.email,
    })

    emailSent.value = true
    // The backend answers the same whether or not the address has an account, so no text
    // here may say that an email was sent
    showSuccess(t('auth.resetInstructionsSentGeneric'))
  }
  catch (error: unknown) {
    formError.value = failureMessage(error, t('auth.validEmailRequired'))
  }
  finally {
    isSubmitting.value = false
    void restoreLostFocus()
  }
}

const tryAnotherEmail = () => {
  emailSent.value = false
  form.value.email = ''
  void restoreLostFocus()
}

useHead({
  title: computed(() => t('auth.forgotPassword')),
})

definePageMeta({
  layout: 'auth',
})
</script>

<template>
  <AuthPage
    :title="emailSent ? $t('auth.checkYourEmail') : $t('auth.forgotPasswordTitle')"
    :subtitle="emailSent ? null : $t('auth.forgotPasswordSubtitle')"
  >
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
      v-if="!emailSent"
      :state="form"
      class="space-y-5"
      @submit.prevent="handleSubmit"
    >
      <UFormField
        :label="$t('auth.emailAddress')"
        name="email"
        required
        :error="emailError"
      >
        <UInput
          v-model="form.email"
          type="email"
          :placeholder="$t('auth.enterEmail')"
          autocomplete="email"
          required
          :disabled="isSubmitting"
          class="w-full"
        />
      </UFormField>

      <UButton
        type="submit"
        size="lg"
        block
        :label="$t('auth.sendResetLink')"
        :loading="isSubmitting"
        :disabled="isSubmitting || !isFormValid"
      />
    </UForm>

    <div
      v-else
      class="space-y-5"
    >
      <div
        role="alert"
        class="space-y-2"
      >
        <p class="wrap-anywhere text-highlighted">
          {{ $t('auth.resetInstructionsSent', { email: form.email }) }}
        </p>
        <p class="text-sm text-muted">
          {{ $t('auth.linkExpiresIn1Hour') }}
        </p>
      </div>

      <UButton
        size="lg"
        color="neutral"
        variant="soft"
        block
        :label="$t('auth.tryAnotherEmail')"
        @click="tryAnotherEmail"
      />
    </div>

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
