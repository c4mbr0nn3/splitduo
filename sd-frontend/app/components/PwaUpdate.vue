<script setup lang="ts">
import { useOnline } from '@vueuse/core'

const { $pwa } = useNuxtApp()

// One message at a time, so they never pile up on a phone: offline, then update, then install
const isOnline = useOnline()
const isVisible = computed(() => !!$pwa?.needRefresh && isOnline.value)

const updateApp = async () => {
  await $pwa?.updateServiceWorker(true)
}
</script>

<template>
  <ClientOnly>
    <PwaMessage :visible="isVisible">
      <div class="flex flex-wrap items-center gap-x-4 gap-y-2 py-2 ps-5 pe-2">
        <p class="min-w-0 font-medium">
          {{ $t('pwa.updateAvailable') }}
        </p>
        <UButton
          icon="i-lucide-refresh-cw"
          color="neutral"
          variant="subtle"
          :label="$t('common.refresh')"
          @click="updateApp"
        />
      </div>
    </PwaMessage>
  </ClientOnly>
</template>
