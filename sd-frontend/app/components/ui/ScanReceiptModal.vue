<template>
  <UModal
    v-model:open="isOpen"
    :title="$t('expenses.scanReceipt')"
    :close="false"
    :dismissible="false"
    :fullscreen="isSmallScreen"
    :ui="{
      content: 'sm:max-w-md',
      body: 'flex flex-1 flex-col overflow-y-auto',
    }"
    @after:leave="emit('closed')"
  >
    <template #body>
      <!-- One size in every phase, so nothing jumps while the scan moves on. It gives way
           only when enlarged text needs the room: the words matter more than the picture. -->
      <div class="relative flex h-80 min-h-24 items-center justify-center overflow-hidden rounded-2xl bg-accented">
        <img
          v-if="receiptImageUrl"
          :src="receiptImageUrl"
          :alt="$t('expenses.scan.imageAlt')"
          class="absolute inset-0 size-full object-contain"
        >
        <UIcon
          v-else
          name="i-lucide-receipt"
          class="size-12 text-toned"
        />
      </div>

      <div
        role="status"
        class="mt-5 shrink-0 text-center"
      >
        <template v-if="statusText">
          <p class="font-display text-xl font-semibold text-balance text-highlighted">
            <UIcon
              :name="statusIcon.name"
              class="me-1 size-5 align-[-0.15em]"
              :class="statusIcon.class"
            />
            {{ statusText }}
          </p>
          <p
            v-if="hintText"
            class="mt-1 text-sm text-balance text-toned"
          >
            {{ hintText }}
          </p>
        </template>
      </div>

      <!-- Not in the footer slot: a fixed footer of enlarged buttons would leave no room
           for the words above it, while in here everything scrolls together -->
      <div
        v-if="isWorking || phase === 'error'"
        class="mt-auto shrink-0 pt-5"
      >
        <UButton
          v-if="isWorking"
          variant="ghost"
          color="neutral"
          size="lg"
          block
          :label="$t('expenses.scan.cancel')"
          @click="onCancel"
        />
        <div
          v-else
          class="flex w-full min-w-0 flex-col gap-2"
        >
          <!-- Sending an unreadable file again can only fail again -->
          <UButton
            v-if="isUnreadable"
            size="lg"
            block
            icon="i-lucide-image"
            @click="emit('chooseAnother')"
          >
            {{ $t('expenses.scan.chooseAnother') }}
          </UButton>
          <UButton
            v-else
            size="lg"
            block
            icon="i-lucide-rotate-cw"
            :label="$t('common.retry')"
            @click="onRetry"
          />
          <UButton
            variant="ghost"
            color="neutral"
            size="lg"
            block
            icon="i-lucide-pencil"
            @click="onEnterManually"
          >
            <!-- In the slot, because the label prop cuts off text that does not fit -->
            {{ $t('expenses.scan.enterManually') }}
          </UButton>
          <UButton
            variant="ghost"
            color="neutral"
            size="lg"
            block
            :label="$t('common.close')"
            @click="onClose"
          />
        </div>
      </div>
    </template>
  </UModal>
</template>

<script setup lang="ts">
import { useMediaQuery } from '@vueuse/core'

interface Props {
  modelValue: boolean
  /** Group the expense belongs to when it is typed in by hand after a failed scan */
  groupId?: string | null
}
const props = withDefaults(defineProps<Props>(), {
  groupId: null,
})

const emit = defineEmits<{
  'update:modelValue': [value: boolean]
  'closed': []
  'chooseAnother': []
}>()

const { phase, receiptImageUrl, cancelScan, retryScan, dismissScan } = useReceiptScan()
const { t } = useI18n()

const isSmallScreen = useMediaQuery('(max-width: 639px)')

const isOpen = computed({
  get: () => props.modelValue,
  set: val => emit('update:modelValue', val),
})

const isWorking = computed(() => phase.value === 'preparing' || phase.value === 'analyzing')

// Without a picture the file never got as far as the scan
const isUnreadable = computed(() => phase.value === 'error' && !receiptImageUrl.value)

const statusText = computed(() => {
  if (phase.value === 'preparing') return t('expenses.scan.preparing')
  if (phase.value === 'analyzing') return t('expenses.scan.analyzing')
  if (phase.value === 'success') return t('expenses.scan.success')
  if (phase.value === 'error') return t('expenses.scan.errorTitle')
  return ''
})

const hintText = computed(() => {
  if (phase.value === 'analyzing') return t('expenses.scan.analyzingHint')
  if (phase.value === 'success') return t('expenses.scan.successHint')
  if (isUnreadable.value) return t('expenses.scan.unreadableHint')
  if (phase.value === 'error') return t('expenses.scan.errorHint')
  return ''
})

const statusIcon = computed(() => {
  if (phase.value === 'success') return { name: 'i-lucide-check', class: 'text-success' }
  if (phase.value === 'error') return { name: 'i-lucide-circle-alert', class: 'text-error' }
  return { name: 'i-lucide-loader-2', class: 'motion-safe:animate-spin text-toned' }
})

const onCancel = () => {
  cancelScan()
  emit('update:modelValue', false)
}

const onRetry = () => {
  void retryScan()
}

const onClose = () => {
  dismissScan()
  emit('update:modelValue', false)
}

const onEnterManually = async () => {
  onClose()
  await navigateTo({ path: '/expenses/add', query: props.groupId ? { groupId: props.groupId } : {} })
}
</script>
