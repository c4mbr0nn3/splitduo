import { afterEach, describe, expect, it, vi } from 'vitest'

import { focusFirstError } from './focusFirstError'

const mountForm = (title: string, split: string): HTMLElement => {
  document.body.innerHTML = `<form>${title}<section>${split}</section></form>`
  const section = document.querySelector('section')!
  Element.prototype.scrollIntoView = vi.fn()
  return section
}

afterEach(() => {
  document.body.innerHTML = ''
})

describe('focusFirstError', () => {
  it('goes to a field in error before the split', async () => {
    const section = mountForm('<input id="title" aria-invalid="true">', '<p role="alert">Too much</p><input aria-invalid="true">')

    await focusFirstError(section)

    expect(document.activeElement?.id).toBe('title')
  })

  it('shows the split message and focuses the first share', async () => {
    const section = mountForm('<input id="title">', '<p role="alert">Too much</p><input id="share" aria-invalid="true">')

    await focusFirstError(section)

    expect(section.querySelector('[role="alert"]')!.scrollIntoView).toHaveBeenCalled()
    expect(document.activeElement?.id).toBe('share')
  })

  it('focuses the first checkbox when nobody is included', async () => {
    const section = mountForm('', '<p role="alert">Pick someone</p><button id="check" role="checkbox"></button><input aria-invalid="true" disabled>')

    await focusFirstError(section)

    expect(document.activeElement?.id).toBe('check')
  })

  it('leaves focus alone when nothing is wrong', async () => {
    const section = mountForm('<input id="title">', '<input id="share">')

    await focusFirstError(section)

    expect(document.activeElement).toBe(document.body)
  })
})
