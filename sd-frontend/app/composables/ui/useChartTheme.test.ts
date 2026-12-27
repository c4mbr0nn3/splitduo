import { describe, it, expect, beforeEach, afterEach } from 'vitest'
import { effectScope, nextTick, reactive, watch, type EffectScope } from 'vue'

import useChartTheme from './useChartTheme'

// Mirrors the color mode module: the theme's class follows the value in a watcher
const applyTheme = (mode: string) => {
  document.documentElement.style.setProperty('--sd-chart', mode === 'dark' ? '#abc8c1' : '#00695d')
}

let colorMode: { value: string }
let scope: EffectScope

beforeEach(() => {
  colorMode = reactive({ value: 'light' })
  useState<unknown>('color-mode', () => colorMode)
  applyTheme('light')
  scope = effectScope()
  scope.run(() => watch(() => colorMode.value, applyTheme))
})

afterEach(() => {
  scope.stop()
  document.documentElement.removeAttribute('style')
})

describe('useChartTheme', () => {
  it('returns the colors of the current theme', () => {
    const { chartTheme } = scope.run(() => useChartTheme())!

    expect(chartTheme.value).toMatchObject({ mode: 'light', markColor: '#00695d' })
  })

  it('switches to the new theme\'s colors, not the ones being left', async () => {
    const { chartTheme } = scope.run(() => useChartTheme())!

    colorMode.value = 'dark'
    await nextTick()

    expect(chartTheme.value).toMatchObject({ mode: 'dark', markColor: '#abc8c1' })
  })

  it('scales chart labels with the reader\'s text size', () => {
    document.documentElement.style.fontSize = '32px'

    const { chartTheme } = scope.run(() => useChartTheme())!

    expect(chartTheme.value.fontSize).toBe('24px')
  })
})
