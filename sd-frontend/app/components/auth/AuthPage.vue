<template>
  <!-- Button labels wrap here instead of being cut, so enlarged text still says what each action does.
       A single Italian word can be wider than the button, hence the breaks inside words; browsers need `lang` to place a hyphen there. -->
  <div
    :lang="locale"
    class="**:data-[slot=label]:text-clip **:data-[slot=label]:min-w-0 **:data-[slot=label]:hyphens-auto **:data-[slot=label]:whitespace-normal **:data-[slot=label]:wrap-anywhere mx-auto flex min-h-dvh w-full max-w-md flex-col justify-center pt-8 pb-[max(2rem,env(safe-area-inset-bottom))]"
  >
    <NuxtLink
      to="/"
      class="mb-8 flex w-fit items-center gap-2.5 rounded-xl"
    >
      <!-- The name is written next to it, so the mark needs no text of its own -->
      <img
        src="/logo.svg"
        alt=""
        class="size-9 shrink-0"
      >
      <span class="font-display text-2xl font-semibold text-highlighted">SplitDuo</span>
    </NuxtLink>

    <div class="mb-6">
      <UiCardHeader
        size="lg"
        :title="title"
        :subtitle="subtitle"
      />
    </div>

    <UCard>
      <slot />
    </UCard>

    <div
      v-if="$slots.footer"
      class="mt-3 flex justify-center text-center"
    >
      <slot name="footer" />
    </div>
  </div>
</template>

<script setup lang="ts">
const { locale } = useI18n()

interface Props {
  title: string
  subtitle?: string | null
}
withDefaults(defineProps<Props>(), {
  subtitle: null,
})
</script>
