<template>
  <UButton
    ref="scanButton"
    icon="i-lucide-scan-line"
    size="lg"
    color="neutral"
    variant="soft"
    :aria-label="$t('expenses.scanReceipt')"
    :title="$t('expenses.scanReceipt')"
    :loading="isScanning"
    :disabled="isScanning"
    @click="fileInput?.click()"
  >
    <span class="hidden sm:inline">{{ $t('expenses.scanReceipt') }}</span>
  </UButton>
  <input
    ref="fileInput"
    type="file"
    accept="image/*"
    capture="environment"
    class="hidden"
    @change="onFileSelected"
  >
  <UiScanReceiptModal
    v-model="modalOpen"
    :group-id="groupId"
    @closed="focusScanButton"
    @choose-another="fileInput?.click()"
  />
</template>

<script setup lang="ts">
import type { ComponentPublicInstance } from 'vue'

interface Props {
  groupId?: string | null
}
const props = withDefaults(defineProps<Props>(), {
  groupId: null,
})

const { scanReceipt, isScanning, clearReceiptImage } = useReceiptScan()
const fileInput = ref<HTMLInputElement | null>(null)
const scanButton = useTemplateRef<ComponentPublicInstance>('scanButton')
const modalOpen = ref(false)

// The button is disabled while scanning, so the dialog cannot hand focus back to it by itself
const focusScanButton = () => {
  scanButton.value?.$el.focus()
}

const onFileSelected = async (event: Event) => {
  const target = event.target as HTMLInputElement
  const file = target.files?.[0]
  if (!file) return
  // An expense typed in by hand attaches the last photo: never one from an earlier scan
  clearReceiptImage()
  modalOpen.value = true
  await scanReceipt(file, props.groupId)
  target.value = ''
}
</script>
