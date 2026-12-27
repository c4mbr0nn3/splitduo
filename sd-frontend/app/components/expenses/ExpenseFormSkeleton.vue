<template>
  <!-- Holds the place of ExpensesExpenseForm while its page loads. The page shows the title. -->
  <div
    role="status"
    class="w-full max-w-2xl"
  >
    <span class="sr-only">{{ $t('common.loading') }}</span>
    <UCard>
      <div class="grid grid-cols-2 gap-x-3 gap-y-4 sm:gap-5">
        <!-- Amount and title always take the full width, payer and date only on phones -->
        <div
          v-for="field in 6"
          :key="field"
          :class="{ 'col-span-2': field <= 4, 'sm:col-span-1': field === 3 || field === 4 }"
        >
          <USkeleton class="h-4 w-24 rounded-full" />
          <USkeleton
            class="mt-2 rounded-xl"
            :class="field === 1 ? 'h-16' : 'h-11'"
          />
        </div>
      </div>
      <div class="mt-8 divide-y divide-default">
        <div
          v-for="row in 3"
          :key="row"
          class="flex min-h-16 items-center gap-3"
        >
          <USkeleton class="size-8 rounded-full" />
          <USkeleton class="h-4 w-28 rounded-full" />
          <USkeleton class="ms-auto h-9 w-24 rounded-xl" />
        </div>
      </div>
      <USkeleton class="mt-6 h-12 rounded-full" />
    </UCard>
  </div>
</template>
