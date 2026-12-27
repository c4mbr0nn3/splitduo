import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'

import LoginPage from './index.vue'
import { apiMock } from '~/composables/api/base.mock'
import { noConnection, refused, serverError, technical, tooManyAttempts } from '~/tests/apiFailures'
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

let page: VueWrapper

const logIn = async () => {
  await page.get('input[type="email"]').setValue('ann@example.com')
  await page.get('input[type="password"]').setValue('some-password')
  await page.get('form').trigger('submit')
  await flushPromises()
}

const alertText = () => page.get('[role="alert"]').text()

describe('login page', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    i18n.global.locale.value = 'en'
    page = mount(LoginPage, { attachTo: document.body, global: { mocks: { $t: i18n.global.t } } })
  })
  afterEach(() => page.unmount())

  it('says there is no connection, and lets people try again', async () => {
    apiMock.post.mockRejectedValue(noConnection())
    await logIn()

    expect(alertText()).toContain('Check your connection')

    await logIn()
    expect(apiMock.post).toHaveBeenCalledTimes(2)
  })

  it('says there were too many attempts, without promising a minute', async () => {
    apiMock.post.mockRejectedValue(tooManyAttempts())
    await logIn()

    expect(alertText()).toContain('Too many attempts. Wait up to 15 minutes')
  })

  it('explains a refused login the same way for everyone, with what to do next', async () => {
    apiMock.post.mockRejectedValue(refused('Invalid email or password', 401))
    await logIn()

    expect(alertText()).toContain('Check your email and password')
    expect(alertText()).toContain('wait 15 minutes or reset your password')
    expect(alertText()).not.toMatch(/locked/i)
  })

  it('does not blame the details when the server fails', async () => {
    apiMock.post.mockRejectedValue(serverError())
    await logIn()

    expect(alertText()).toBe('Something went wrong. Try again in a moment.')
    expect(page.text()).not.toMatch(technical)
  })

  it('tells password managers what the fields are', () => {
    expect(page.get('input[type="email"]').attributes('autocomplete')).toBe('username')
    expect(page.get('input[type="password"]').attributes('autocomplete')).toBe('current-password')
  })
})
