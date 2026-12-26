import { afterEach, describe, expect, it } from 'vitest'

import { restoreLostFocus } from './restoreLostFocus'

afterEach(() => {
  document.body.innerHTML = ''
})

describe('restoreLostFocus', () => {
  it('moves focus to the page heading when the focused control is gone', async () => {
    document.body.innerHTML = '<main><h1 tabindex="-1">Members</h1><button>Delete</button></main>'
    const button = document.querySelector('button')!
    button.focus()
    button.remove()

    await restoreLostFocus()

    expect(document.activeElement?.tagName).toBe('H1')
  })

  it('waits for the confirm dialog that is still closing', async () => {
    document.body.innerHTML = '<main><h1 tabindex="-1">Members</h1></main><div role="dialog"><button>Delete</button></div>'
    document.querySelector('button')!.focus()
    setTimeout(() => document.querySelector('[role="dialog"]')!.remove(), 80)

    await restoreLostFocus()

    expect(document.activeElement?.tagName).toBe('H1')
  })

  it('leaves focus alone when a control still has it', async () => {
    document.body.innerHTML = '<main><h1 tabindex="-1">Members</h1><button>Edit</button></main>'
    document.querySelector('button')!.focus()

    await restoreLostFocus()

    expect(document.activeElement?.tagName).toBe('BUTTON')
  })
})
