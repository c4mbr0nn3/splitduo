<template>
  <div
    :class="[
      'flex items-start gap-2',
      variant === 'centered' ? 'justify-center' : 'flex-1',
    ]"
  >
    <UButton
      v-if="backTo"
      icon="i-lucide-arrow-left"
      color="neutral"
      variant="ghost"
      square
      class="-ms-2.5"
      :aria-label="$t('common.back')"
      @click="handleBack"
    />
    <div :class="variant === 'centered' ? 'text-center w-full' : 'flex-1 min-w-0'">
      <h1 :class="getDefaultTitleClass">
        {{ title }}
      </h1>
      <p
        v-if="subtitle"
        class="text-sm text-muted mt-1"
      >
        {{ subtitle }}
      </p>
    </div>
    <slot name="actions" />
  </div>
</template>

<script setup lang="ts">
interface Props {
  title: string
  subtitle?: string | null
  backTo?: string | null
  variant?: 'default' | 'centered'
  size?: 'md' | 'lg'
}
const props = withDefaults(defineProps<Props>(), {
  subtitle: null,
  backTo: null,
  variant: 'default',
  size: 'md',
})

const emit = defineEmits<{
  back: []
}>()

const getDefaultTitleClass = computed(() => {
  if (props.variant === 'centered') {
    if (props.size === 'lg') {
      return 'font-display text-3xl font-semibold tracking-tight text-highlighted text-center text-balance'
    }
    return 'font-display text-2xl font-semibold tracking-tight text-highlighted text-center text-balance'
  }
  if (props.size === 'lg') {
    return 'font-display text-3xl/10 sm:text-4xl/10 font-semibold tracking-tight text-highlighted text-balance wrap-break-word'
  }
  return 'font-display text-2xl/8 py-1 font-semibold tracking-tight text-highlighted text-balance wrap-break-word'
})

const { goBack } = useSmartBack(props.backTo ?? '')

const handleBack = () => {
  if (props.backTo) {
    emit('back')
    goBack()
  }
}
</script>
