import { nextTick } from 'vue'

/**
 * Call after an action that removes the focused control (deleting a row, a Retry
 * button that disappears). The browser then drops focus to <body>, and keyboard and
 * screen reader users lose their place; the page heading is the closest sensible spot.
 * Does nothing while something still has focus.
 */
export async function restoreLostFocus(): Promise<void> {
  await nextTick()
  if (document.activeElement && document.activeElement !== document.body) return
  document.querySelector<HTMLElement>('main h1, h1')?.focus()
}
