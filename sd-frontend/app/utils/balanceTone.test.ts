import { describe, it, expect } from 'vitest'
import { balanceTone } from './balanceTone'

describe('balanceTone', () => {
  it.each([
    [12.5, 'text-success'],
    [-12.5, 'text-error'],
    [0, 'text-highlighted'],
    ['-3', 'text-error'],
  ])('maps %s to %s', (balance, tone) => {
    expect(balanceTone(balance)).toBe(tone)
  })

  it('treats a rounding residue as settled', () => {
    expect(balanceTone(0.001)).toBe('text-highlighted')
    expect(balanceTone(-0.004)).toBe('text-highlighted')
  })
})
