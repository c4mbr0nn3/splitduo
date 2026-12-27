interface ChartTheme {
  mode: 'dark' | 'light'
  markColor: string
  labelColor: string
  gridColor: string
  fontFamily: string
  /** In px, because charts do not understand rem; follows the reader's text size */
  fontSize: string
}

const LABEL_SIZE_REM = 0.75

const readTheme = (mode: ChartTheme['mode']): ChartTheme => {
  const root = getComputedStyle(document.documentElement)
  const cssVariable = (name: string) => root.getPropertyValue(name).trim()
  return {
    mode,
    markColor: cssVariable('--sd-chart'),
    labelColor: cssVariable('--ui-text-toned'),
    gridColor: cssVariable('--ui-border'),
    fontFamily: cssVariable('--font-sans'),
    fontSize: `${Math.round(LABEL_SIZE_REM * (parseFloat(root.fontSize) || 16))}px`,
  }
}

/**
 * The app's design tokens as plain values, for charts that cannot take a class.
 */
export default function useChartTheme() {
  const colorMode = useColorMode()
  const currentMode = () => colorMode.value === 'dark' ? 'dark' : 'light'

  const chartTheme = shallowRef(readTheme(currentMode()))

  // Read after the flush: only then does <html> carry the new theme's class, and
  // reading earlier would return the colors of the theme being left.
  watch(currentMode, (mode) => {
    chartTheme.value = readTheme(mode)
  }, { flush: 'post' })

  return { chartTheme: readonly(chartTheme) }
}
