<template>
  <UModal
    v-model:open="isOpen"
    :title="$t('expenses.receiptPreview')"
  >
    <template #body>
      <div class="max-h-[65dvh] overflow-auto rounded-2xl bg-accented">
        <!-- The button below does the same for keyboard users -->
        <img
          v-if="imageUrl"
          :src="imageUrl"
          :alt="$t('expenses.receiptPreview')"
          class="h-auto"
          :class="zoomed ? 'max-w-none cursor-zoom-out' : 'w-full cursor-zoom-in'"
          @click="zoomed = !zoomed"
        >
      </div>
    </template>
    <template #footer>
      <div class="flex w-full flex-wrap justify-end gap-2">
        <UButton
          :icon="zoomed ? 'i-lucide-zoom-out' : 'i-lucide-zoom-in'"
          :label="zoomed ? $t('expenses.fit') : $t('expenses.zoom')"
          color="neutral"
          variant="ghost"
          @click="zoomed = !zoomed"
        />
        <UButton
          :label="$t('expenses.close')"
          @click="isOpen = false"
        />
      </div>
    </template>
  </UModal>
</template>

<script setup lang="ts">
interface Props {
  modelValue: boolean
  imageUrl?: string | null
}
const props = withDefaults(defineProps<Props>(), {
  imageUrl: null,
})

const emit = defineEmits<{
  'update:modelValue': [value: boolean]
}>()

const zoomed = ref(false)

const isOpen = computed({
  get: () => props.modelValue,
  set: (val) => {
    if (!val) zoomed.value = false
    emit('update:modelValue', val)
  },
})
</script>
