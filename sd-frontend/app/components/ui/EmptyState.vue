<template>
  <div class="text-center py-10">
    <UIcon
      :name="icon"
      :class="iconClass"
    />
    <h2 class="mt-4 font-display text-xl font-semibold text-highlighted text-balance">
      {{ title }}
    </h2>
    <p
      v-if="subtitle"
      class="mt-1 text-sm text-muted text-balance"
    >
      {{ subtitle }}
    </p>
    <div
      v-if="$slots.action"
      class="mt-5"
    >
      <slot name="action" />
    </div>
  </div>
</template>

<script setup lang="ts">
interface Props {
  icon: string
  title: string
  subtitle?: string | null
  iconClass?: string
}
withDefaults(defineProps<Props>(), {
  subtitle: null,
  iconClass: 'size-10 text-muted mx-auto',
})
</script>
