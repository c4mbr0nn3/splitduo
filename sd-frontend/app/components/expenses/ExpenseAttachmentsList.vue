<template>
  <div>
    <p
      v-if="hasLoadFailed"
      role="alert"
      class="text-sm text-error"
    >
      {{ $t('toasts.attachments.loadFailed') }}
    </p>
    <p
      v-else-if="attachments.length === 0 && !isLoading"
      class="text-sm text-muted"
    >
      {{ $t('expenses.attachments.empty') }}
    </p>

    <ul
      v-if="attachments.length > 0"
      class="divide-y divide-default"
    >
      <li
        v-for="attachment in attachments"
        :key="attachment.id"
        class="flex items-center gap-2 py-2 first:pt-0 last:pb-0"
      >
        <button
          type="button"
          class="flex min-w-0 flex-1 flex-wrap items-center gap-x-3 gap-y-1 rounded-2xl p-1 text-start transition-colors hover:bg-muted focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
          :title="attachment.filenameOriginal"
          @click="openAttachment(attachment)"
        >
          <!-- The name beside it already says what the picture is -->
          <img
            v-if="isImage(attachment) && thumbnailUrl(attachment)"
            :src="thumbnailUrls[attachment.id]"
            alt=""
            class="size-12 shrink-0 rounded-xl object-cover"
          >
          <span
            v-else
            class="flex size-12 shrink-0 items-center justify-center rounded-xl bg-accented"
          >
            <UIcon
              :name="isImage(attachment) ? 'i-lucide-image' : 'i-lucide-file-text'"
              class="size-6 text-toned"
            />
          </span>
          <!-- Drops below the picture when enlarged text leaves too little room beside it -->
          <span class="min-w-0 grow basis-32">
            <span class="line-clamp-2 text-sm font-medium wrap-anywhere text-highlighted">
              {{ attachment.filenameOriginal }}
            </span>
            <span class="block text-xs text-muted tabular-nums">
              {{ formatFileSize(attachment.sizeBytes) }}
            </span>
          </span>
          <!-- Pictures open in the preview, any other file is saved to the device -->
          <UIcon
            v-if="!isImage(attachment)"
            name="i-lucide-download"
            class="size-5 shrink-0 text-toned"
            role="img"
            :aria-label="$t('expenses.attachments.download')"
          />
        </button>
        <UButton
          v-if="!readOnly"
          icon="i-lucide-trash-2"
          color="neutral"
          variant="ghost"
          square
          class="shrink-0"
          :aria-label="`${$t('expenses.attachments.deleteButton')}: ${attachment.filenameOriginal}`"
          @click="confirmDelete(attachment)"
        />
      </li>
    </ul>

    <!-- One row: the first load does not know how many there are, an upload adds one -->
    <div
      v-if="isLoading"
      role="status"
      class="flex items-center gap-3 p-1"
      :class="{ 'mt-2': attachments.length > 0 }"
    >
      <span class="sr-only">{{ $t('common.loading') }}</span>
      <USkeleton class="size-12 shrink-0 rounded-xl" />
      <div class="min-w-0 flex-1 space-y-2">
        <USkeleton class="h-4 w-40 max-w-full rounded-full" />
        <USkeleton class="h-3 w-16 rounded-full" />
      </div>
    </div>
    <UiReceiptPreviewModal
      v-model="isPreviewOpen"
      :image-url="previewUrl"
    />
  </div>
</template>

<script setup lang="ts">
import type { ExpenseAttachment } from '~/types/domain'

interface Props {
  groupId: string
  expenseId: string
  readOnly?: boolean
  /**
   * Optional shared useExpenseAttachments instance. When provided, the
   * component uses its reactive state and methods so uploads performed by the
   * parent (e.g. the edit page's "Add receipt") show up in this list. When
   * omitted, the component creates its own instance (standalone usage).
   */
  instance?: ReturnType<typeof useExpenseAttachments>
}
const props = defineProps<Props>()

const { t, locale } = useI18n()
const modal = useModal()
const { attachments, isLoading, fetchAttachments, downloadAttachment, getAttachmentUrl, removeAttachment } = props.instance ?? useExpenseAttachments(props.groupId, props.expenseId)

const hasLoadFailed = ref(false)
const isPreviewOpen = ref(false)
const previewUrl = ref<string | null>(null)

const isImage = (attachment: ExpenseAttachment): boolean => attachment.mimeType.startsWith('image/')

const formatFileSize = (sizeBytes: number | string): string => {
  const kilobytes = Number(sizeBytes) / 1024
  const isLarge = kilobytes >= 1024
  return new Intl.NumberFormat(locale.value, {
    style: 'unit',
    unit: isLarge ? 'megabyte' : 'kilobyte',
    maximumFractionDigits: isLarge ? 1 : 0,
  }).format(isLarge ? kilobytes / 1024 : Math.max(1, kilobytes))
}

// Thumbnails are fetched once per attachment and cached in a reactive record so
// re-renders (e.g. after a delete) don't re-download every image.
const thumbnailUrls = ref<Record<string, string>>({})

const thumbnailUrl = (attachment: ExpenseAttachment): string | null => {
  const cached = thumbnailUrls.value[attachment.id]
  if (cached) return cached
  // Kick off the fetch; the URL is stored when it resolves.
  getAttachmentUrl(attachment).then((url) => {
    if (url) thumbnailUrls.value[attachment.id] = url
  })
  return null
}

const openAttachment = async (attachment: ExpenseAttachment): Promise<void> => {
  if (isImage(attachment)) {
    const url = await getAttachmentUrl(attachment)
    if (!url) return
    previewUrl.value = url
    isPreviewOpen.value = true
    return
  }
  await downloadAttachment(attachment)
}

const confirmDelete = async (attachment: ExpenseAttachment): Promise<void> => {
  const confirmed = await modal.error({
    title: t('expenses.attachments.deleteTitle'),
    subtitle: t('expenses.attachments.deleteConfirm'),
    content: t('expenses.attachments.deleteContent'),
    confirmText: t('expenses.attachments.deleteButton'),
    cancelText: t('common.cancel'),
  })
  if (!confirmed) return

  try {
    await removeAttachment(attachment.id)
    await restoreLostFocus()
  }
  catch {
    // Error shown via toast
  }
}

// Revoke the preview object URL when the modal closes.
watch(isPreviewOpen, (open) => {
  if (!open && previewUrl.value) {
    URL.revokeObjectURL(previewUrl.value)
    previewUrl.value = null
  }
})

onMounted(() => {
  fetchAttachments().catch(() => {
    // The toast fades, and an empty list would claim there are no receipts
    hasLoadFailed.value = true
  })
})
</script>
