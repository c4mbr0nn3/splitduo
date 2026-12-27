import { describe, it, expect } from 'vitest'
import { mount } from '@vue/test-utils'
import ShareBar from './ShareBar.vue'

const segments = [
  { key: 'a', name: 'Ann', amount: 30, slots: [1] },
  { key: 'b', name: 'Bob', amount: 10, slots: [2] },
]

describe('ShareBar', () => {
  it('cuts the bar in proportion to the amounts', () => {
    const shares = mount(ShareBar, { props: { segments } }).element.children

    expect((shares[0] as HTMLElement).style.flexGrow).toBe('30')
    expect((shares[1] as HTMLElement).style.flexGrow).toBe('10')
  })

  it('leaves out people with no share', () => {
    const bar = mount(ShareBar, { props: { segments: [...segments, { key: 'c', name: 'Cy', amount: 0, slots: [3] }] } })

    expect(bar.element.children).toHaveLength(2)
  })

  it('is described to screen readers when it has a label', () => {
    const bar = mount(ShareBar, { props: { segments, label: 'Ann 30, Bob 10' } })

    expect(bar.attributes('role')).toBe('img')
    expect(bar.attributes('aria-label')).toBe('Ann 30, Bob 10')
  })

  it('is hidden from screen readers without a label', () => {
    expect(mount(ShareBar, { props: { segments } }).attributes('aria-hidden')).toBe('true')
  })
})
