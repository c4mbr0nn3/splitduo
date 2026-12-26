<template>
  <AuthPage
    :title="$t('auth.twoFactorVerification')"
    :subtitle="$t('auth.enterVerificationCode')"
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
    <!-- With enlarged text the tabs stack, so their words stay whole. The sliding indicator only moves
         sideways, so the selected tab then carries the fill itself. Fixed radii: full rounding would turn a
         track several lines tall into an ellipse. -->
    <UTabs
      v-model="activeTab"
      :items="tabs"
      class="w-full"
      :ui="{
        list: 'bg-accented rounded-3xl @max-[15rem]:flex-col',
        indicator: 'rounded-[1.25rem] @max-[15rem]:hidden',
        trigger: 'rounded-[1.25rem] px-2 @max-[15rem]:data-[state=active]:bg-inverted',
      }"
      @update:model-value="formError = ''"
    >
      <template #totp>
        <div class="space-y-5 pt-4">
          <p
            id="totp-instructions"
            class="text-sm text-toned"
          >
            {{ $t('auth.enter6DigitCode') }}
          </p>
          <!-- The six boxes share the width, so they still fit when text is enlarged -->
          <UPinInput
            ref="totpInput"
            v-model="totpCode"
            :length="6"
            type="number"
            otp
            autofocus
            autocomplete="one-time-code"
            role="group"
            aria-labelledby="totp-instructions"
            class="flex w-full sm:gap-2"
            :ui="{ base: 'h-14 w-full min-w-0 flex-1 p-0 text-xl font-semibold' }"
            :disabled="isLoading"
          />
          <UButton
            size="lg"
            block
            :label="$t('auth.verify')"
            :loading="isLoading"
            :disabled="totpCode.length < 6"
            @click="verify('totp', totpCode.join(''))"
          />
        </div>
      </template>

      <template #backup>
        <div class="space-y-5 pt-4">
          <UFormField
            :label="$t('auth.backupCode')"
            :help="$t('auth.enterBackupCode')"
          >
            <UInput
              ref="backupInput"
              v-model="backupCode"
              :placeholder="$t('auth.backupCodePlaceholder')"
              class="w-full"
              :disabled="isLoading"
            />
          </UFormField>
          <UButton
            size="lg"
            block
            :label="$t('auth.verify')"
            :loading="isLoading"
            :disabled="!backupCode"
            @click="verify('backup', backupCode)"
          />
        </div>
      </template>
    </UTabs>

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

<script setup lang="ts">
import type { AuthResponse } from '~/types/domain'

const { t } = useI18n()
useHead({ title: computed(() => t('auth.twoFactorVerification')) })

definePageMeta({
  layout: 'auth',
})

const { pendingChallengeToken, completeTwoFactorLogin } = useAuth()
const api = useApi()
const { showSuccess } = useNotifications()

// Guard: must have a pending challenge token
onMounted(() => {
  if (!pendingChallengeToken.value) {
    navigateTo('/')
  }
})

const tabs = computed(() => [
  { label: t('auth.authenticatorApp'), slot: 'totp' },
  { label: t('auth.backupCode'), slot: 'backup' },
])
const activeTab = ref('0')

const totpCode = ref<number[]>([])
const backupCode = ref('')
const isLoading = ref(false)
const formError = ref('')
const totpInput = useTemplateRef('totpInput')
const backupInput = useTemplateRef('backupInput')

// Auto-submit when 6 digits are entered
watch(totpCode, (val) => {
  if (val.length === 6) {
    verify('totp', val.join(''))
  }
})

const verify = async (codeType: string, code: string) => {
  if (!pendingChallengeToken.value) {
    await navigateTo('/')
    return
  }

  isLoading.value = true
  formError.value = ''
  try {
    const response = await api.post<AuthResponse>('/auth/verify-2fa', {
      challengeToken: pendingChallengeToken.value,
      code,
      codeType,
    })

    if (response.success && response.data) {
      completeTwoFactorLogin(response.data)
      showSuccess(t('auth.loginSuccessfulRedirect'))
      await navigateTo('/dashboard')
    }
    else {
      formError.value = response.error?.message || t('auth.verificationFailed')
      resetCode(codeType)
    }
  }
  catch (error: unknown) {
    formError.value = describeFailure(error)
    resetCode(codeType)
  }
  finally {
    isLoading.value = false
    if (formError.value) await focusCodeField(codeType)
  }
}

// The error's own message is technical (method, URL, status), so the status picks the words
const describeFailure = (error: unknown): string => {
  const status = typeof error === 'object' && error !== null && 'statusCode' in error ? error.statusCode : undefined
  if (status === 429) return t('auth.tooManyAttempts')
  if (status === 400 || status === 401) return t('auth.codeNotAccepted')
  return t('auth.verificationFailed')
}

// The fields are disabled while the code is checked, which drops focus; the next step is to type again
const focusCodeField = async (codeType: string) => {
  await nextTick()
  if (codeType === 'totp') totpInput.value?.inputsRef[0]?.$el?.focus()
  else backupInput.value?.inputRef?.focus()
}

const resetCode = (codeType: string) => {
  if (codeType === 'totp') totpCode.value = []
  else backupCode.value = ''
}
</script>
