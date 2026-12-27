<template>
  <section :aria-label="$t('dashboard.quickActions')">
    <UButton
      v-if="mainAction"
      :to="mainAction.to"
      :icon="mainAction.icon"
      :label="mainAction.label"
      size="lg"
      block
      @click="mainAction.onClick?.()"
    />
    <!-- Icons only where the three labels leave room for them on one line -->
    <div class="mt-3 flex flex-wrap gap-2">
      <UButton
        v-for="action in otherActions"
        :key="action.id"
        :to="action.to"
        :icon="action.icon"
        :label="action.label"
        color="neutral"
        variant="soft"
        class="min-h-10 grow justify-center px-2 text-sm"
        :ui="{ leadingIcon: 'hidden sm:block' }"
        @click="action.onClick?.()"
      />
    </div>
  </section>
</template>

<script setup lang="ts">
export interface QuickAction {
  id: string
  label: string
  icon: string
  to?: string
  onClick?: () => void
}

const props = defineProps<{
  actions: QuickAction[]
}>()

const mainAction = computed(() => props.actions[0])
const otherActions = computed(() => props.actions.slice(1))
</script>
