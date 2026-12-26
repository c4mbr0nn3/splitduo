import { nextTick } from 'vue'

const DIALOG_POLL_MS = 50
const DIALOG_WAIT_MS = 1000

/** A closing dialog still holds focus, and drops it only when its animation ends. */
async function waitForDialogToClose(): Promise<void> {
  for (let waited = 0; waited < DIALOG_WAIT_MS; waited += DIALOG_POLL_MS) {
    if (!document.querySelector('[role="dialog"], [role="alertdialog"]')) return
    await new Promise(resolve => setTimeout(resolve, DIALOG_POLL_MS))
  }
}

/**
 * Call after an action that removes the focused control (deleting a row, a Retry
 * button that disappears). The browser then drops focus to <body>, and keyboard and
 * screen reader users lose their place; the page heading is the closest sensible spot.
 * Does nothing while something still has focus.
 */
export async function restoreLostFocus(): Promise<void> {
  await nextTick()
  await waitForDialogToClose()
  if (document.activeElement && document.activeElement !== document.body) return
  document.querySelector<HTMLElement>('main h1, h1')?.focus()
}
