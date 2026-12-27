<template>
  <AuthPage :title="$t('auth.welcomeBack')">
    <UAlert
      v-if="formError"
      role="alert"
      color="error"
      variant="soft"
      icon="i-lucide-circle-alert"
      :title="formError"
      class="mb-5"
    />
    <UAuthForm
      :fields="fields"
      :submit="{ label: $t('auth.login'), loading: isLoading, size: 'lg' }"
      @submit="onSubmit"
    />
    <template #footer>
      <UButton
        to="/forgot-password"
        :label="$t('auth.forgotPassword')"
        color="neutral"
        variant="ghost"
      />
    </template>
  </AuthPage>
</template>

<script setup lang="ts">
const { t } = useI18n()

useHead({
  title: computed(() => t('auth.login')),
})

definePageMeta({
  layout: 'auth',
  middleware: defineNuxtRouteMiddleware(() => {
    const { user } = useAuth()
    if (user.value) {
      return navigateTo('/dashboard')
    }
  }),
})

const fields = computed(() => [
  {
    name: 'email',
    type: 'email',
    label: t('auth.email'),
    placeholder: t('auth.enterEmail'),
    autocomplete: 'username',
    required: true,
  },
  {
    name: 'password',
    type: 'password',
    label: t('auth.password'),
    placeholder: t('auth.enterPassword'),
    autocomplete: 'current-password',
    required: true,
  },
])

const { login, isLoading } = useAuth()
const { showSuccess } = useNotifications()
const { failureMessage } = useFailureMessage()

const formError = ref('')

async function onSubmit(event: { data: Record<string, unknown> }) {
  formError.value = ''
  const { data } = event
  const email = String(data.email || '')
  const password = String(data.password || '')
  if (!email || !password) {
    formError.value = t('auth.fillAllFields')
    return
  }

  try {
    const result = await login({
      email,
      password,
    })

    if (result.success) {
      if (result.requiresTwoFactor) {
        await navigateTo('/auth/verify')
      }
      else {
        showSuccess(t('auth.loginSuccessful'))
        await navigateTo('/dashboard')
      }
    }
    else {
      // The API gives one answer for an unknown email, a wrong password and a locked account,
      // so the text covers all three and must not mention a lock.
      formError.value = failureMessage(result.error, t('auth.loginFailedHelp'))
      void restoreLostFocus()
    }
  }
  catch {
    formError.value = t('failures.unexpected')
  }
}
</script>
