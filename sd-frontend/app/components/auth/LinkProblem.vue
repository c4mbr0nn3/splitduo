<template>
  <div class="space-y-5">
    <p
      role="alert"
      class="text-highlighted"
    >
      {{ message }}
    </p>
    <UButton
      v-if="retryable"
      size="lg"
      block
      :label="$t('common.retry')"
      @click="emit('retry')"
    />
  </div>
</template>

<script setup lang="ts">
// For an email link that could not be checked, or that is cut off. Neither means that the
// link is invalid: only the backend can say that.
interface Props {
  message: string
  retryable?: boolean
}
withDefaults(defineProps<Props>(), {
  retryable: false,
})
const emit = defineEmits<{ retry: [] }>()
</script>
