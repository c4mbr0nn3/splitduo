<script setup lang="ts">
const { t } = useI18n()
const route = useRoute()
const { confirmEmailChange } = useUsers()
const { clearSession } = useAuth()

const token = computed(() =>
  typeof route.query.token === 'string' ? route.query.token : '',
)

const state = ref<'idle' | 'loading' | 'done' | 'error'>('idle')

async function confirm() {
  if (!token.value) {
    state.value = 'error'
    return
  }

  state.value = 'loading'

  try {
    await confirmEmailChange(token.value)
    // The refresh token was revoked server-side; clear the local session too
    // so the old address does not linger in the UI until the next API call.
    // Do not call logout(): it navigates home and would hide the success copy.
    clearSession()
    state.value = 'done'
  }
  catch {
    state.value = 'error'
  }
  void restoreLostFocus()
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
    <div
      v-if="state === 'done' || state === 'error'"
      class="space-y-5"
    >
      <p
        role="alert"
        class="text-highlighted"
      >
        {{ state === 'done' ? $t('confirmEmailChange.success') : $t('confirmEmailChange.error') }}
      </p>
      <UButton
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
      :disabled="!token"
      @click="confirm"
    />
  </AuthPage>
</template>
