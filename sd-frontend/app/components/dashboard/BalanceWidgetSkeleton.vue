<template>
  <div v-if="lead">
    <div class="flex h-5 items-center justify-between gap-3">
      <USkeleton class="h-4 w-28" />
      <USkeleton class="h-4 w-16" />
    </div>
    <div class="mt-5 flex h-7 items-center">
      <USkeleton class="h-5 w-24" />
    </div>
    <div class="flex h-10 sm:h-12 items-center">
      <USkeleton class="h-8 sm:h-10 w-48 sm:w-60" />
    </div>
    <div class="mt-4 flex h-5 items-center gap-6">
      <USkeleton class="h-4 w-32" />
      <USkeleton class="h-4 w-28" />
    </div>
  </div>

  <div
    v-else
    class="flex h-15.5 items-end justify-between gap-4"
  >
    <div class="space-y-2">
      <USkeleton class="h-4 w-28" />
      <USkeleton class="h-5 w-20" />
    </div>
    <USkeleton class="h-7 w-28" />
  </div>
</template>

<script setup lang="ts">
withDefaults(defineProps<{ lead?: boolean }>(), { lead: false })
</script>
