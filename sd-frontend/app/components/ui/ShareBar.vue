<template>
  <div
    class="flex w-full"
    :class="[SIZES[size].bar]"
    :role="label ? 'img' : undefined"
    :aria-label="label || undefined"
    :aria-hidden="label ? undefined : true"
  >
    <div
      v-for="segment in visibleSegments"
      :key="segment.key"
      class="@container flex min-w-1.5 overflow-hidden transition-[flex-grow] duration-350 ease-[cubic-bezier(0.2,0.9,0.3,1)]"
      :class="SIZES[size].segment"
      :style="{ flex: `${segment.amount} 1 0` }"
    >
      <!-- A subgroup is one share held by several people, so its fills touch -->
      <div
        v-for="(slot, index) in segment.slots.length ? segment.slots : [null]"
        :key="index"
        class="flex flex-1 items-center justify-center min-w-0"
        :class="personFill(slot)"
      >
        <span
          v-if="size === 'lg' && index === 0 && segment.slots.length <= 1"
          class="hidden @min-[3.5rem]:block truncate px-2 text-sm font-semibold"
        >{{ segment.name }}</span>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
export interface ShareSegment {
  key: string
  name: string
  amount: number
  /** Color slots of the people behind this share; more than one for a subgroup */
  slots: (number | null)[]
}

interface Props {
  segments: ShareSegment[]
  size?: 'sm' | 'md' | 'lg'
  /** Spoken description. Leave out when the same figures are in text next to the bar. */
  label?: string | null
}

const props = withDefaults(defineProps<Props>(), {
  size: 'md',
  label: null,
})

const SIZES = {
  sm: { bar: 'h-2 gap-0.5', segment: 'rounded-full' },
  md: { bar: 'h-5 gap-1', segment: 'rounded-md' },
  lg: { bar: 'h-12 gap-1', segment: 'rounded-xl' },
} as const

const visibleSegments = computed(() => props.segments.filter(segment => segment.amount > 0))
</script>
