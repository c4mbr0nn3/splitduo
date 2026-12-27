<script setup lang="ts">
import { useOnline } from '@vueuse/core'

const deferredPrompt = ref<BeforeInstallPromptEvent | null>(null)
const isInstalled = ref(false)

interface BeforeInstallPromptEvent extends Event {
  prompt: () => Promise<void>
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>
}

// One message at a time, so they never pile up on a phone: offline, then update, then install
const { $pwa } = useNuxtApp()
const isOnline = useOnline()
const isVisible = computed(() =>
  !!deferredPrompt.value && !isInstalled.value && isOnline.value && !$pwa?.needRefresh,
)

const isStandalone = (): boolean =>
  window.matchMedia('(display-mode: standalone)').matches
  || (window.navigator as Navigator & { standalone?: boolean }).standalone === true

const handleBeforeInstallPrompt = (event: Event) => {
  event.preventDefault()
  deferredPrompt.value = event as BeforeInstallPromptEvent
}

const handleAppInstalled = () => {
  deferredPrompt.value = null
  isInstalled.value = true
}

const installApp = async () => {
  if (!deferredPrompt.value) return

  deferredPrompt.value.prompt()
  const { outcome } = await deferredPrompt.value.userChoice

  if (outcome === 'accepted') {
    isInstalled.value = true
  }

  deferredPrompt.value = null
}

onMounted(() => {
  if (import.meta.client) {
    isInstalled.value = isStandalone()
    window.addEventListener('beforeinstallprompt', handleBeforeInstallPrompt)
    window.addEventListener('appinstalled', handleAppInstalled)
  }
})

onBeforeUnmount(() => {
  window.removeEventListener('beforeinstallprompt', handleBeforeInstallPrompt)
  window.removeEventListener('appinstalled', handleAppInstalled)
})
</script>

<template>
  <ClientOnly>
    <PwaMessage :visible="isVisible">
      <UButton
        icon="i-lucide-download"
        color="neutral"
        variant="soft"
        size="lg"
        :label="$t('pwa.installApp')"
        @click="installApp"
      />
    </PwaMessage>
  </ClientOnly>
</template>
