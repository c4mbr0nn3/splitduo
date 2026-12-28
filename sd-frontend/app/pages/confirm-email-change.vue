<script setup lang="ts">
const { t } = useI18n()
const route = useRoute()
const { confirmEmailChange } = useUsers()
const { user, clearSession, logout, initialize } = useAuth()
const { failureMessage } = useFailureMessage()

const token = computed(() =>
  typeof route.query.token === 'string' ? route.query.token : '',
)

const state = ref<'idle' | 'loading' | 'done' | 'invalid' | 'incomplete'>(token.value ? 'idle' : 'incomplete')
const formError = ref('')
const changedUserId = ref<string>()
const isLoggingOut = ref(false)

// The link works for whoever has it, so another account may be signed in here
const otherAccount = computed(() =>
  state.value === 'done' && user.value?.id !== changedUserId.value ? user.value : null,
)

const finalMessage = computed(() => {
  if (otherAccount.value) return t('confirmEmailChange.successOtherAccount', { current: otherAccount.value.email })
  if (state.value === 'done') return t('confirmEmailChange.success')
  if (state.value === 'invalid') return t('confirmEmailChange.error')
  if (state.value === 'incomplete') return t('auth.linkIncompleteHelp')
  return ''
})

async function confirm() {
  formError.value = ''
  state.value = 'loading'

  try {
    // Another tab may have logged in or switched account since this page opened
    await initialize()
    changedUserId.value = await confirmEmailChange(token.value)
    // The changed account's refresh tokens were revoked server-side; clear its local session
    // too, so the old address does not linger in the UI until the next API call.
    // Do not call logout(): it navigates home and would hide the success copy. The auth
    // plugin leaves pages with the signed-out layout alone, so this one stays.
    if (user.value?.id === changedUserId.value) clearSession()
    state.value = 'done'
  }
  catch (error: unknown) {
    const refused = apiFailure(error) === 'refused'
    state.value = refused ? 'invalid' : 'idle'
    if (!refused) formError.value = failureMessage(error, '')
  }
  void restoreLostFocus()
}

const switchAccount = async () => {
  isLoggingOut.value = true
  await logout()
}

useHead({
  title: computed(() => t('confirmEmailChange.title')),
})

// Opened from an email, often signed out, so the app's navigation has no place here
definePageMeta({
  layout: 'auth',
})
</script>

<template>
  <AuthPage
    :title="$t('confirmEmailChange.title')"
    :subtitle="state === 'idle' || state === 'loading' ? $t('confirmEmailChange.description') : null"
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
    <div
      v-if="finalMessage"
      class="space-y-5"
    >
      <p
        role="alert"
        class="wrap-anywhere text-highlighted"
      >
        {{ finalMessage }}
      </p>
      <UButton
        v-if="otherAccount"
        size="lg"
        block
        :label="$t('auth.logOutAndLogIn')"
        :loading="isLoggingOut"
        @click="switchAccount"
      />
      <UButton
        v-else
        to="/"
        size="lg"
        block
        class="text-center"
        :color="state === 'done' ? 'primary' : 'neutral'"
        :variant="state === 'done' ? 'solid' : 'soft'"
        :label="$t('confirmEmailChange.login')"
      />
    </div>

    <UButton
      v-else
      size="lg"
      block
      :label="$t('confirmEmailChange.confirm')"
      :loading="state === 'loading'"
      @click="confirm"
    />

    <template
      v-if="otherAccount"
      #footer
    >
      <UButton
        to="/"
        :label="$t('nav.dashboard')"
        color="neutral"
        variant="ghost"
      />
    </template>
  </AuthPage>
</template>
