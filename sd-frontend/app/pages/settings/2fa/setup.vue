<template>
  <div class="mx-auto w-full max-w-2xl py-6 sm:py-8">
    <UiCardHeader
      size="lg"
      :title="$t('twoFactor.title')"
      :subtitle="$t('twoFactor.subtitle')"
      back-to="/profile"
      class="mb-6"
    />

    <UCard v-if="view === 'status'">
      <div class="flex flex-wrap items-center justify-between gap-x-4 gap-y-4">
        <p
          class="flex min-w-0 flex-[1_1_14rem] items-center gap-3 font-medium"
          :class="user?.twoFactorEnabled ? 'text-success' : 'text-highlighted'"
        >
          <UIcon
            :name="user?.twoFactorEnabled ? 'i-lucide-shield-check' : 'i-lucide-shield-off'"
            class="size-5 shrink-0"
          />
          <span class="min-w-0">{{ user?.twoFactorEnabled ? $t('twoFactor.active') : $t('twoFactor.notSetUp') }}</span>
        </p>

        <UButton
          v-if="user?.twoFactorEnabled"
          color="error"
          variant="soft"
          size="lg"
          class="w-full justify-center sm:w-auto"
          @click="view = 'disabling'"
        >
          {{ $t('twoFactor.disable') }}
        </UButton>
        <UButton
          v-else
          size="lg"
          class="w-full justify-center sm:w-auto"
          :loading="isLoading"
          @click="startSetup"
        >
          {{ $t('twoFactor.setUpAuthenticator') }}
        </UButton>
      </div>
    </UCard>

    <!-- Steps 1 and 2 share a view, so the codes are saved before the setup can be confirmed -->
    <div
      v-if="view === 'enrolling'"
      class="space-y-4"
    >
      <UCard>
        <h2
          id="two-factor-scan"
          class="font-display text-xl font-semibold text-highlighted wrap-break-word"
        >
          {{ $t('twoFactor.step1ScanQR') }}
        </h2>
        <p class="mt-1 text-sm text-toned">
          {{ $t('twoFactor.scanQRDescription') }}
        </p>

        <!-- QR code — rendered from uqr SVG string (library-generated, not user input).
             White in both themes: scanners need dark modules on a light margin. -->
        <!-- eslint-disable vue/no-v-html -->
        <div
          v-if="qrSvg"
          role="img"
          aria-labelledby="two-factor-scan"
          class="mx-auto mt-5 w-60 max-w-full rounded-2xl bg-white p-[min(1.25rem,6%)]"
          v-html="qrSvg"
        />
        <!-- eslint-enable vue/no-v-html -->

        <div class="mt-5 border-t border-default pt-4">
          <p class="text-sm text-toned">
            {{ $t('twoFactor.enterSecretManually') }}
          </p>
          <div class="mt-1 flex items-center justify-between gap-3">
            <code class="min-w-0 font-mono text-base text-highlighted wrap-anywhere">{{ setupData?.secret }}</code>
            <UButton
              color="neutral"
              variant="soft"
              icon="i-lucide-copy"
              square
              class="shrink-0"
              :aria-label="$t('profile.copyToClipboard')"
              @click="copySecret"
            />
          </div>
        </div>
      </UCard>

      <UCard>
        <h2 class="font-display text-xl font-semibold text-highlighted wrap-break-word">
          {{ $t('twoFactor.step2SaveBackupCodes') }}
        </h2>
        <p class="mt-1 text-sm text-toned">
          {{ $t('twoFactor.saveBackupCodesDescription') }}
        </p>

        <ul
          ref="codeList"
          class="mt-4 grid grid-cols-[repeat(auto-fill,minmax(min(8rem,100%),1fr))] gap-x-6 gap-y-2 font-mono text-base text-highlighted tabular-nums selection:bg-inverted selection:text-inverted"
        >
          <li
            v-for="code in setupData?.backupCodes"
            :key="code"
            class="wrap-anywhere"
          >
            {{ code }}
          </li>
        </ul>

        <UButton
          color="neutral"
          variant="soft"
          class="mt-4"
          :icon="codesCopied ? 'i-lucide-check' : 'i-lucide-copy'"
          @click="copyBackupCodes"
        >
          <span aria-live="polite">{{ codesCopied ? $t('common.copied') : $t('profile.copyToClipboard') }}</span>
        </UButton>
        <p
          v-if="codesCopyFailed"
          role="alert"
          class="mt-3 text-sm text-error"
        >
          {{ $t('twoFactor.copyCodesFailed') }}
        </p>

        <div class="mt-5 space-y-5 border-t border-default pt-5">
          <UCheckbox
            v-model="savedCodes"
            size="lg"
            :label="$t('twoFactor.savedCodes')"
          />
          <div class="flex sm:justify-end">
            <UButton
              size="lg"
              class="w-full justify-center sm:w-auto"
              :disabled="!savedCodes"
              @click="view = 'verifying'"
            >
              {{ $t('twoFactor.continue') }}
            </UButton>
          </div>
        </div>
      </UCard>
    </div>

    <UCard v-if="view === 'verifying'">
      <h2
        id="two-factor-verify"
        class="font-display text-xl font-semibold text-highlighted wrap-break-word"
      >
        {{ $t('twoFactor.step3Verify') }}
      </h2>
      <p class="mt-1 text-sm text-toned">
        {{ $t('twoFactor.verifyDescription') }}
      </p>

      <UPinInput
        ref="codeInput"
        v-model="verifyCode"
        :length="6"
        type="number"
        otp
        size="xl"
        role="group"
        aria-labelledby="two-factor-verify"
        :disabled="isLoading"
        class="mt-5 flex-wrap"
      />

      <div class="mt-6 flex flex-col-reverse gap-3 sm:flex-row sm:justify-end">
        <UButton
          color="neutral"
          variant="ghost"
          size="lg"
          class="justify-center"
          @click="view = 'enrolling'"
        >
          {{ $t('twoFactor.back') }}
        </UButton>
        <UButton
          size="lg"
          class="justify-center"
          :loading="isLoading"
          :disabled="verifyCode.length < 6"
          @click="confirmSetup"
        >
          {{ $t('twoFactor.enable2FA') }}
        </UButton>
      </div>
    </UCard>

    <UCard v-if="view === 'disabling'">
      <h2 class="font-display text-xl font-semibold text-highlighted wrap-break-word">
        {{ $t('twoFactor.disableTitle') }}
      </h2>
      <p class="mt-1 text-sm text-toned">
        {{ $t('twoFactor.disableDescription') }}
      </p>

      <UFormField
        :label="$t('twoFactor.currentPassword')"
        class="mt-5"
      >
        <UInput
          ref="disablePasswordInput"
          v-model="disablePassword"
          type="password"
          :disabled="isLoading"
          class="w-full"
        />
      </UFormField>

      <div class="mt-6 flex flex-col-reverse gap-3 sm:flex-row sm:justify-end">
        <UButton
          color="neutral"
          variant="ghost"
          size="lg"
          class="justify-center"
          @click="view = 'status'"
        >
          {{ $t('twoFactor.cancel') }}
        </UButton>
        <UButton
          color="error"
          variant="soft"
          size="lg"
          class="justify-center"
          :loading="isLoading"
          :disabled="!disablePassword"
          @click="confirmDisable"
        >
          {{ $t('twoFactor.disable2FA') }}
        </UButton>
      </div>
    </UCard>
  </div>
</template>

<script setup lang="ts">
import type { TwoFactorSetup } from '~/types/domain'
import { refAutoReset } from '@vueuse/core'

const { t } = useI18n()
useHead({ title: computed(() => t('twoFactor.title')) })

definePageMeta({
  layout: 'default',
  middleware: 'auth',
})

const { user, initialize } = useAuth()
const { initiateSetup, verifySetup, disable, isLoading } = use2FA()

type View = 'status' | 'enrolling' | 'verifying' | 'disabling'

const view = ref<View>('status')
const setupData = ref<TwoFactorSetup | null>(null)
const qrSvg = ref<string | null>(null)
const savedCodes = ref(false)
const verifyCode = ref<number[]>([])
const disablePassword = ref('')

// Every step replaces the button that led to it
watch(view, () => restoreLostFocus())

const startSetup = async () => {
  const data = await initiateSetup()
  if (data) {
    setupData.value = data
    // Render QR code SVG from the TOTP URI
    try {
      const { renderSVG } = await import('uqr')
      qrSvg.value = renderSVG(data.qrCodeUri)
    }
    catch {
      // uqr not installed — show fallback text
      qrSvg.value = null
    }
    view.value = 'enrolling'
  }
}

const copySecret = () => {
  if (setupData.value?.secret) {
    navigator.clipboard.writeText(setupData.value.secret)
  }
}

const codeList = useTemplateRef<HTMLElement>('codeList')
const codesCopied = refAutoReset(false, 2000)
const codesCopyFailed = ref(false)

const writeToClipboard = async (text: string): Promise<boolean> => {
  try {
    await navigator.clipboard.writeText(text)
    return true
  }
  catch {
    return false
  }
}

// Self-hosted instances often run on plain http, where browsers offer no clipboard API.
// This older way copies the selection. If it fails too, the codes stay selected, so
// people can copy them by hand.
const copySelectedCodes = (): boolean => {
  const selection = window.getSelection()
  if (!codeList.value || !selection) return false
  selection.selectAllChildren(codeList.value)
  const isCopied = document.execCommand('copy')
  if (isCopied) selection.removeAllRanges()
  return isCopied
}

// Losing these codes can lock someone out, so success is only shown when the copy worked
const copyBackupCodes = async () => {
  const codes = (setupData.value?.backupCodes ?? []).join('\n')
  const isCopied = await writeToClipboard(codes) || copySelectedCodes()
  codesCopied.value = isCopied
  codesCopyFailed.value = !isCopied
}

// The fields are disabled while a request runs, so they can only take focus afterwards
const codeInput = useTemplateRef('codeInput')
const disablePasswordInput = useTemplateRef('disablePasswordInput')

const confirmSetup = async () => {
  const code = verifyCode.value.join('')
  try {
    await verifySetup(code)
    await initialize()
    view.value = 'status'
  }
  catch {
    verifyCode.value = []
    await nextTick()
    codeInput.value?.inputsRef?.[0]?.$el?.focus()
  }
}

const modal = useModal()

const confirmDisable = async () => {
  const confirmed = await modal.error({
    title: t('twoFactor.disableConfirmTitle'),
    subtitle: t('twoFactor.disableConfirmSubtitle'),
    content: t('twoFactor.disableConfirmContent'),
    confirmText: t('twoFactor.disableConfirmButton'),
    cancelText: t('common.cancel'),
  })

  if (!confirmed) return

  try {
    await disable(disablePassword.value)
    await initialize()
    disablePassword.value = ''
    view.value = 'status'
  }
  catch {
    disablePassword.value = ''
    // Waits for the confirmation dialog to close, which would otherwise take focus back
    await restoreLostFocus()
    disablePasswordInput.value?.inputRef?.focus()
  }
}
</script>
