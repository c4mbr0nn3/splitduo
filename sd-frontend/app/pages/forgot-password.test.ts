import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'

import ForgotPasswordPage from './forgot-password.vue'
import { apiMock } from '~/composables/api/base.mock'
import { noConnection, technical, tooManyAttempts } from '~/tests/apiFailures'
import { i18n } from '~/tests/i18n'

const showSuccess = vi.hoisted(() => vi.fn())

vi.mock('~/composables/api/base', () => ({ default: () => apiMock }))
vi.mock('vue-i18n', async importOriginal => ({
  ...(await importOriginal<object>()),
  useI18n: () => i18n.global,
}))
vi.mock('~/composables/utils/useNotifications', () => ({
  default: () => ({ showError: vi.fn(), showSuccess }),
}))
vi.mock('#app/composables/head', () => ({ useHead: vi.fn() }))

let page: VueWrapper

const askForLink = async () => {
  await page.get('input[type="email"]').setValue('ann@example.com')
  await page.get('form').trigger('submit')
  await flushPromises()
}

describe('forgot password page', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    i18n.global.locale.value = 'en'
    page = mount(ForgotPasswordPage, { attachTo: document.body, global: { mocks: { $t: i18n.global.t } } })
  })
  afterEach(() => page.unmount())

  it('asks to check the email after the request succeeded, without confirming the account', async () => {
    apiMock.post.mockResolvedValue({ success: true })
    await askForLink()

    expect(page.get('h1').text()).toBe('Check Your Email')
    expect(page.get('[role="alert"]').text()).toContain('If ann@example.com is registered')
    expect(showSuccess).toHaveBeenCalledWith(expect.stringMatching(/^If your email is registered/))
  })

  it.each([
    ['there is no connection', noConnection, 'Check your connection'],
    ['there were too many attempts', tooManyAttempts, 'Wait up to 15 minutes'],
  ])('stays on the form when %s, so people can try again', async (_, failure, text) => {
    apiMock.post.mockRejectedValueOnce(failure())
    await askForLink()

    expect(page.get('h1').text()).toBe('Forgot Password?')
    expect(page.get('[role="alert"]').text()).toContain(text)
    expect(page.text()).not.toMatch(technical)
    expect(showSuccess).not.toHaveBeenCalled()

    apiMock.post.mockResolvedValue({ success: true })
    await askForLink()
    expect(page.get('h1').text()).toBe('Check Your Email')
  })
})
