<script setup lang="ts">
const { t } = useI18n()
const isOffline = ref(false)
let onlineTimeout: ReturnType<typeof setTimeout> | null = null

const showBackOnlineToast = () => {
  const { showSuccess } = useNotifications()
  onlineTimeout = setTimeout(() => {
    showSuccess(t('pwa.backOnline'))
  }, 300)
}

const handleOffline = () => {
  isOffline.value = true
}

const handleOnline = () => {
  if (!isOffline.value) return
  isOffline.value = false
  showBackOnlineToast()
}

onMounted(() => {
  if (import.meta.client) {
    isOffline.value = !navigator.onLine
    window.addEventListener('offline', handleOffline)
    window.addEventListener('online', handleOnline)
  }
})

onBeforeUnmount(() => {
  window.removeEventListener('offline', handleOffline)
  window.removeEventListener('online', handleOnline)
  if (onlineTimeout) {
    clearTimeout(onlineTimeout)
  }
})
</script>

<template>
  <ClientOnly>
    <PwaMessage :visible="isOffline">
      <p class="flex items-center gap-3 px-5 py-3">
        <UIcon
          name="i-lucide-wifi-off"
          class="size-5 shrink-0 text-warning"
        />
        <span class="min-w-0">{{ $t('pwa.offline') }}</span>
      </p>
    </PwaMessage>
  </ClientOnly>
</template>
