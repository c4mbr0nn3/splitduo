<template>
  <div>
    <USkeleton class="h-12 w-full rounded-full" />
    <div class="mt-3 flex gap-2">
      <USkeleton
        v-for="i in 3"
        :key="i"
        class="h-10 grow rounded-full"
      />
    </div>
  </div>
</template>
