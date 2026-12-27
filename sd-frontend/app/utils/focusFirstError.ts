import { nextTick } from 'vue'

/**
 * Call after a form refused to save, to take the user to the first problem.
 * The split has one message for all its fields, so that message is brought into
 * view together with the first share.
 */
export async function focusFirstError(splitSection: HTMLElement | null): Promise<void> {
  await nextTick()
  const firstInvalid = splitSection?.closest('form')?.querySelector<HTMLElement>('[aria-invalid="true"]:not(:disabled)')
  if (firstInvalid && !splitSection?.contains(firstInvalid)) {
    firstInvalid.focus()
    return
  }

  const splitMessage = splitSection?.querySelector('[role="alert"]')
  if (!splitMessage) return
  splitMessage.scrollIntoView({ block: 'center' })
  // With nobody included every share is disabled, and the checkboxes are the way out
  const shareOrCheckbox = firstInvalid ?? splitSection?.querySelector<HTMLElement>('[role="checkbox"]')
  shareOrCheckbox?.focus({ preventScroll: true })
}
