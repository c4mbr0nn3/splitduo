import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'

import VerifyPage from './verify.vue'
import { apiMock } from '~/composables/api/base.mock'
import { noConnection, refused, technical, tooManyAttempts } from '~/tests/apiFailures'
import { i18n } from '~/tests/i18n'

vi.mock('~/composables/api/base', () => ({ default: () => apiMock }))
vi.mock('vue-i18n', async importOriginal => ({
  ...(await importOriginal<object>()),
  useI18n: () => i18n.global,
}))
vi.mock('~/composables/utils/useNotifications', () => ({
  default: () => ({ showError: vi.fn(), showSuccess: vi.fn() }),
}))
vi.mock('#app/composables/head', () => ({ useHead: vi.fn() }))

const challenge = vi.hoisted(() => ({ value: 'challenge' as string | null }))
vi.mock('~/composables/auth/useAuth', () => ({
  default: () => ({ pendingChallengeToken: challenge, completeTwoFactorLogin: vi.fn() }),
}))

let page: VueWrapper

const openBackupTab = async () => {
  // The tabs switch on mousedown, not on click
  await page.findAll('[role="tab"]')[1]!.trigger('mousedown', { button: 0 })
  await flushPromises()
}

const backupInput = () => page.get<HTMLInputElement>('input[placeholder="xxxx-yyyyy"]')

const submitWithEnter = async () => {
  await backupInput().setValue('abcd-12345')
  // happy-dom does not turn Enter into a submit, so ask the form for what a browser does
  const form = backupInput().element.form
  const button = form?.querySelector<HTMLButtonElement>('button[type="submit"]:not(:disabled)')
  if (button) form!.requestSubmit(button)
  await flushPromises()
}

describe('two-factor page', () => {
  beforeEach(async () => {
    vi.clearAllMocks()
    i18n.global.locale.value = 'en'
    page = mount(VerifyPage, { attachTo: document.body, global: { mocks: { $t: i18n.global.t } } })
    await openBackupTab()
  })
  afterEach(() => page.unmount())

  it('submits a backup code with Enter, once', async () => {
    apiMock.post.mockResolvedValue({ success: true, data: {} })
    await submitWithEnter()

    expect(apiMock.post).toHaveBeenCalledTimes(1)
    expect(apiMock.post).toHaveBeenCalledWith('/auth/verify-2fa', {
      challengeToken: 'challenge', code: 'abcd-12345', codeType: 'backup',
    })
  })

  it('tells password managers that the field takes a one-time code', () => {
    expect(backupInput().attributes('autocomplete')).toBe('one-time-code')
  })

  it.each([
    ['no connection', noConnection, 'Check your connection'],
    ['too many attempts', tooManyAttempts, 'Wait up to 15 minutes'],
    ['a refused code', () => refused('Invalid verification code', 401), 'That code wasn\'t accepted'],
  ])('has its own message for %s', async (_, failure, text) => {
    apiMock.post.mockRejectedValue(failure())
    await submitWithEnter()

    expect(page.get('[role="alert"]').text()).toContain(text)
    expect(page.text()).not.toMatch(technical)
  })
})
