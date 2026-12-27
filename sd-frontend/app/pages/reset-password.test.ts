import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'

import ResetPasswordPage from './reset-password.vue'
import { apiMock } from '~/composables/api/base.mock'
import { invalidInput, noConnection, refused, serverError, technical, tooManyAttempts } from '~/tests/apiFailures'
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

const route = vi.hoisted(() => ({ path: '/', params: {}, meta: {}, query: {} as Record<string, string> }))
const navigateTo = vi.hoisted(() => vi.fn())
vi.mock('#app/composables/router', async importOriginal => ({
  ...(await importOriginal<object>()),
  useRoute: () => route,
  useRouter: () => ({ afterEach: () => () => {}, options: { history: { state: {} } } }),
  navigateTo,
}))

let page: VueWrapper

const openLink = async (query: Record<string, string> = { email: 'ann@example.com', token: 'tok' }) => {
  route.query = query
  page = mount(ResetPasswordPage, { attachTo: document.body, global: { mocks: { $t: i18n.global.t } } })
  await flushPromises()
}

const title = () => page.get('h1').text()
const alertText = () => page.get('[role="alert"]').text()

describe('reset password page', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    i18n.global.locale.value = 'en'
  })
  afterEach(() => page.unmount())

  it('calls the link invalid when the backend says so', async () => {
    apiMock.get.mockRejectedValue(refused('This password reset link is invalid or has expired.'))
    await openLink()

    expect(title()).toBe('Invalid or Expired Link')
    expect(page.text()).toContain('Request New Link')
  })

  it.each([
    ['there is no connection', noConnection, 'Check your connection'],
    ['there were too many attempts', tooManyAttempts, 'Wait up to 15 minutes'],
    ['the server fails', serverError, 'Something went wrong'],
  ])('does not call the link invalid when %s, and checks it again on request', async (_, failure, text) => {
    apiMock.get.mockRejectedValueOnce(failure()).mockResolvedValue({ success: true, data: true })
    await openLink()

    expect(page.text()).not.toMatch(/invalid|expired/i)
    expect(alertText()).toContain(text)
    expect(page.text()).not.toMatch(technical)

    await page.findAll('button').find(b => b.text() === 'Retry')!.trigger('click')
    await flushPromises()
    expect(page.find('input[type="password"]').exists()).toBe(true)
  })

  it.each<Record<string, string>>([{}, { email: 'ann@example.com' }, { token: 'tok' }])('says that part of the link is missing: %o', async (query) => {
    await openLink(query)

    expect(title()).toBe('Incomplete Link')
    expect(alertText()).toContain('Open it again from the email')
    expect(apiMock.get).not.toHaveBeenCalled()
  })

  const saveNewPassword = async () => {
    apiMock.get.mockResolvedValue({ success: true, data: true })
    await openLink()
    for (const input of page.findAll('input[type="password"]')) await input.setValue('StrongPass1!')
    await page.get('form').trigger('submit')
    await flushPromises()
  }

  it('keeps the form when the new password could not be sent', async () => {
    apiMock.post.mockRejectedValue(noConnection())
    await saveNewPassword()

    expect(alertText()).toContain('Check your connection')
    expect(page.find('form').exists()).toBe(true)
    expect(page.text()).not.toMatch(technical)
  })

  it('offers a new link when this one expired while the form was open', async () => {
    apiMock.post.mockRejectedValue(refused('This password reset link is invalid or has expired.'))
    await saveNewPassword()

    expect(title()).toBe('Invalid or Expired Link')
    expect(page.text()).toContain('Request New Link')
  })

  it('keeps the link when only the new password was refused', async () => {
    apiMock.post.mockRejectedValue(invalidInput())
    await saveNewPassword()

    expect(title()).not.toBe('Invalid or Expired Link')
    expect(page.find('form').exists()).toBe(true)
    expect(alertText()).not.toBe('')
  })
})
