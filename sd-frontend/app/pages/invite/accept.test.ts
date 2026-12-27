import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { ref } from 'vue'

import AcceptInvitationPage from './accept.vue'
import { apiMock } from '~/composables/api/base.mock'
import { invalidInput, noConnection, refused, serverError, technical, tooManyAttempts } from '~/tests/apiFailures'
import { i18n } from '~/tests/i18n'

const showSuccess = vi.hoisted(() => vi.fn())
const showError = vi.hoisted(() => vi.fn())

vi.mock('~/composables/api/base', () => ({ default: () => apiMock }))
vi.mock('vue-i18n', async importOriginal => ({
  ...(await importOriginal<object>()),
  useI18n: () => i18n.global,
}))
vi.mock('~/composables/utils/useNotifications', () => ({
  default: () => ({ showError, showSuccess }),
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

const user = ref<{ email: string } | null>(null)
const logout = vi.hoisted(() => vi.fn())
vi.mock('~/composables/auth/useAuth', () => ({ default: () => ({ user, logout }) }))

let page: VueWrapper

const invitation = { email: 'new@example.com', groupName: 'Home', expiresAt: 0 }

const openLink = async (query: Record<string, string> = { token: 'tok' }) => {
  route.query = query
  page = mount(AcceptInvitationPage, { attachTo: document.body, global: { mocks: { $t: i18n.global.t } } })
  await flushPromises()
}

const createAccount = async () => {
  await page.get('input[placeholder="Enter your first name"]').setValue('Ann')
  await page.get('input[placeholder="Enter your last name"]').setValue('Lee')
  for (const input of page.findAll('input[type="password"]')) await input.setValue('StrongPass1!')
  await page.get('form').trigger('submit')
  await flushPromises()
}

const button = (label: string) => page.findAll('button').find(b => b.text() === label)

describe('accept invitation page', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    vi.useFakeTimers({ toFake: ['setTimeout'] })
    i18n.global.locale.value = 'en'
    user.value = null
    apiMock.get.mockResolvedValue({ success: true, data: invitation })
    apiMock.post.mockResolvedValue({ success: true })
  })
  afterEach(() => {
    page.unmount()
    vi.useRealTimers()
  })

  it('calls the link invalid when the backend says so', async () => {
    apiMock.get.mockRejectedValue(refused('This invitation link has expired.'))
    await openLink()

    expect(page.get('h1').text()).toBe('Invalid or Expired Invitation')
  })

  it.each([
    ['there is no connection', noConnection, 'Check your connection'],
    ['there were too many attempts', tooManyAttempts, 'Wait up to 15 minutes'],
    ['the server fails', serverError, 'Something went wrong'],
  ])('does not call the link invalid when %s, and checks it again on request', async (_, failure, text) => {
    apiMock.get.mockReset().mockRejectedValueOnce(failure()).mockResolvedValue({ success: true, data: invitation })
    await openLink()

    expect(page.text()).not.toMatch(/invalid|expired/i)
    expect(page.get('[role="alert"]').text()).toContain(text)
    expect(page.text()).not.toMatch(technical)

    await button('Retry')!.trigger('click')
    await flushPromises()
    expect(page.get('h1').text()).toBe('Join Home on SplitDuo')
  })

  it('says that part of the link is missing', async () => {
    await openLink({})

    expect(page.get('h1').text()).toBe('Incomplete Link')
  })

  it('tells people to log in when the account already exists', async () => {
    apiMock.post.mockRejectedValue(refused('An account with this email already exists. Please log in.'))
    await openLink()
    await createAccount()

    expect(page.text()).toContain('An account with this email already exists. Please log in.')
    expect(page.text()).toContain('Already have an account? Log in')
    expect(showError).toHaveBeenCalledWith('An account with this email already exists. Please log in.')
  })

  it('says there is no connection when creating the account fails for that reason', async () => {
    apiMock.post.mockRejectedValue(noConnection())
    await openLink()
    await createAccount()

    expect(page.text()).toContain('Check your connection')
    expect(showError).toHaveBeenCalledWith(expect.stringContaining('Check your connection'))
    expect(page.text()).not.toMatch(technical)
  })

  it('goes to login by itself when nobody is signed in', async () => {
    await openLink()
    await createAccount()
    vi.runAllTimers()

    expect(navigateTo).toHaveBeenCalledWith('/')
    expect(logout).not.toHaveBeenCalled()
  })

  describe('when signed in to another account', () => {
    beforeEach(() => {
      user.value = { email: 'old@example.com' }
    })

    it('offers to log out and continue with the new account, and does nothing without a click', async () => {
      await openLink()
      await createAccount()
      vi.runAllTimers()

      expect(page.text()).toContain('still signed in as old@example.com')
      expect(navigateTo).not.toHaveBeenCalled()
      expect(logout).not.toHaveBeenCalled()

      await button('Log out and go to login')!.trigger('click')
      expect(logout).toHaveBeenCalledTimes(1)
    })

    it('offers the same when the invited account already exists', async () => {
      apiMock.post.mockRejectedValue(refused('An account with this email already exists. Please log in.'))
      await openLink()
      await createAccount()

      expect(logout).not.toHaveBeenCalled()
      await button('Log out and go to login')!.trigger('click')
      expect(logout).toHaveBeenCalledTimes(1)
    })

    it('does not offer it to someone already signed in to the invited account', async () => {
      user.value = { email: invitation.email }
      apiMock.post.mockRejectedValue(refused('An account with this email already exists. Please log in.'))
      await openLink()
      await createAccount()

      expect(button('Log out and go to login')).toBeUndefined()
    })

    it.each([
      ['the request never arrived', noConnection],
      ['a name was refused', invalidInput],
    ])('does not offer it when %s', async (_, failure) => {
      apiMock.post.mockRejectedValue(failure())
      await openLink()
      await createAccount()

      expect(page.text()).toContain('try again')
      expect(button('Log out and go to login')).toBeUndefined()
    })
  })
})
