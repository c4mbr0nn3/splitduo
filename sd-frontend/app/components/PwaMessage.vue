<script setup lang="ts">
import { useElementSize } from '@vueuse/core'

interface Props {
  visible: boolean
}
const props = defineProps<Props>()

const message = useTemplateRef<HTMLElement>('message')
const { height } = useElementSize(message, undefined, { box: 'border-box' })

// The message floats over the end of the page, which on a phone is often the main
// button. The extra room lets people scroll that button clear of it. Measured, because
// enlarged text makes the message much taller.
useHead({
  bodyAttrs: {
    style: computed(() => props.visible
      ? `padding-bottom: calc(${Math.ceil(height.value)}px + 2rem + env(safe-area-inset-bottom))`
      : ''),
  },
})
</script>

<template>
  <!-- Always in the page, because screen readers only announce changes inside a status
       region that already exists. Clicks beside the message reach the page below. -->
  <div
    role="status"
    class="pointer-events-none fixed bottom-[calc(1rem+env(safe-area-inset-bottom))] left-[calc(1rem+env(safe-area-inset-left))] right-[calc(1rem+env(safe-area-inset-right))] z-40 flex justify-center"
  >
    <div
      v-if="visible"
      ref="message"
      class="pointer-events-auto max-w-md min-w-0 rounded-3xl bg-raised text-sm text-highlighted shadow-lg ring ring-default"
    >
      <slot />
    </div>
  </div>
</template>
