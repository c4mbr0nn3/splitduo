<script setup lang="ts">
import type { ButtonColor } from '~/composables/ui/useModal'

interface Props {
  title: string
  subtitle?: string
  content?: string
  color?: ButtonColor
  icon?: string
  iconColor?: string
  confirmText?: string
  cancelText?: string
  confirmColor?: ButtonColor | ''
  cancelColor?: ButtonColor
  loading?: boolean
  /** Focused when the dialog closes, instead of whatever had focus when it opened */
  returnFocusTo?: HTMLElement | null
}
const props = withDefaults(defineProps<Props>(), {
  subtitle: '',
  content: '',
  color: 'primary',
  icon: '',
  iconColor: '',
  confirmText: '',
  cancelText: '',
  confirmColor: '',
  cancelColor: 'neutral',
  loading: false,
  returnFocusTo: null,
})

const { t } = useI18n()

const emit = defineEmits<{
  close: [value: boolean]
}>()

const isOpen = defineModel<boolean>('open', { default: true })

const isProcessing = ref(false)

// Compute actual colors with fallbacks
const actualConfirmColor = computed(() => props.confirmColor || props.color)
const actualIconColor = computed(() => props.iconColor || props.color)
const actualConfirmText = computed(() => props.confirmText || t('common.confirm'))
const actualCancelText = computed(() => props.cancelText || t('common.cancel'))

const handleCancel = () => {
  if (isProcessing.value) return
  emit('close', false)
  isOpen.value = false
}

const handleConfirm = async () => {
  if (isProcessing.value) return
  isProcessing.value = true
  emit('close', true)
  isOpen.value = false
  isProcessing.value = false
}

const restoreFocus = (event: Event) => {
  if (!props.returnFocusTo) return
  event.preventDefault()
  props.returnFocusTo.focus()
}

// Handle escape key and overlay click
const handleClose = () => {
  if (!isProcessing.value) {
    handleCancel()
  }
}
</script>

<template>
  <UModal
    v-model:open="isOpen"
    :close="false"
    :content="{ onCloseAutoFocus: restoreFocus }"
    :dismissible="!isProcessing && !loading"
    @update:open="(value) => { if (!value) handleClose() }"
  >
    <!-- The title and description slots, not #header: only these name the dialog for screen readers -->
    <template #title>
      <span class="flex items-start gap-3">
        <UIcon
          v-if="icon"
          :name="icon"
          :class="`text-${actualIconColor}`"
          class="mt-0.5 size-6 shrink-0"
        />
        <span class="min-w-0">{{ title }}</span>
      </span>
    </template>

    <template
      v-if="subtitle"
      #description
    >
      {{ subtitle }}
    </template>

    <template #body>
      <div
        v-if="content"
      >
        {{ content }}
      </div>
    </template>

    <template #footer>
      <div class="flex gap-3 w-full">
        <UButton
          :color="cancelColor"
          variant="ghost"
          :disabled="isProcessing || loading"
          class="ml-auto"
          @click="handleCancel"
        >
          {{ actualCancelText }}
        </UButton>
        <UButton
          :color="actualConfirmColor"
          :loading="isProcessing || loading"
          :disabled="isProcessing || loading"
          @click="handleConfirm"
        >
          {{ actualConfirmText }}
        </UButton>
      </div>
    </template>
  </UModal>
</template>
