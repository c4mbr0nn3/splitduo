import { describe, it, expect, vi, beforeEach } from 'vitest'

import useNotifications from './useNotifications'
import { i18n } from '~/tests/i18n'

const addToast = vi.hoisted(() => vi.fn())

vi.mock('@nuxt/ui/composables/useToast', () => ({ useToast: () => ({ add: addToast }) }))
vi.mock('#app/nuxt', async importOriginal => ({
  ...(await importOriginal<object>()),
  useNuxtApp: () => ({ $i18n: i18n.global }),
}))

const lastTitle = () => addToast.mock.lastCall?.[0].title

describe('useNotifications', () => {
  beforeEach(() => {
    addToast.mockClear()
    i18n.global.locale.value = 'it'
  })

  it.each([
    ['showSuccess', 'Operazione riuscita'],
    ['showError', 'Errore'],
    ['showWarning', 'Attenzione'],
    ['showInfo', 'Informazione'],
  ] as const)('%s has a title in the app language', (show, title) => {
    useNotifications()[show]('message')

    expect(lastTitle()).toBe(title)
  })

  it('follows a language switch after it was created', () => {
    const { showError } = useNotifications()

    i18n.global.locale.value = 'en'
    showError('message')

    expect(lastTitle()).toBe('Error')
  })

  it('keeps a title given by the caller', () => {
    useNotifications().showError('message', 'Custom')

    expect(lastTitle()).toBe('Custom')
  })
})
