import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { ref } from 'vue'

import ConfirmEmailChangePage from './confirm-email-change.vue'
import pageSource from './confirm-email-change.vue?raw'
import { apiMock } from '~/composables/api/base.mock'
import { noConnection, refused, technical, tooManyAttempts } from '~/tests/apiFailures'
import { i18n } from '~/tests/i18n'

const showSuccess = vi.hoisted(() => vi.fn())
const user = ref<{ id: string, email: string } | null>(null)
const clearSession = vi.hoisted(() => vi.fn())
const logout = vi.hoisted(() => vi.fn())
const initialize = vi.hoisted(() => vi.fn())

vi.mock('~/composables/api/base', () => ({ default: () => apiMock }))
vi.mock('vue-i18n', async importOriginal => ({
  ...(await importOriginal<object>()),
  useI18n: () => i18n.global,
}))
vi.mock('~/composables/utils/useNotifications', () => ({
  default: () => ({ showError: vi.fn(), showSuccess }),
}))
vi.mock('~/composables/auth/useAuth', () => ({ default: () => ({ user, clearSession, logout, initialize }) }))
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

const openLink = async (query: Record<string, string> = { token: 'tok' }) => {
  route.query = query
  page = mount(ConfirmEmailChangePage, { attachTo: document.body, global: { mocks: { $t: i18n.global.t } } })
  await flushPromises()
}

const confirmButton = () => page.findAll('button').find(b => b.text() === 'Confirm email change')

const confirm = async () => {
  await confirmButton()!.trigger('click')
  await flushPromises()
}

const alertText = () => page.get('[role="alert"]').text()

describe('confirm email change page', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    i18n.global.locale.value = 'en'
    user.value = null
  })
  afterEach(() => page?.unmount())

  it('says the email was updated and offers to log in', async () => {
    apiMock.post.mockResolvedValue({ success: true })
    await openLink()
    await confirm()

    expect(alertText()).toContain('Email updated')
    expect(page.text()).toContain('Go to login')
  })

  // Pages with another layout go to login when the session ends, which hides the message.
  // Nuxt removes definePageMeta while compiling, so only the source shows the layout.
  it('uses the layout that keeps the page open after the session ends', () => {
    expect(pageSource).toMatch(/definePageMeta\(\{\s*layout: 'auth'/)
  })

  describe('when signed in', () => {
    const changed = { success: true, data: { userId: 'u1' } }

    it('ends the session of the account that changed', async () => {
      user.value = { id: 'u1', email: 'old@example.com' }
      apiMock.post.mockResolvedValue(changed)
      await openLink()
      await confirm()

      expect(clearSession).toHaveBeenCalledTimes(1)
      expect(alertText()).toContain('Email updated. Please log in again')
    })

    it('keeps another account signed in until a click on log out', async () => {
      user.value = { id: 'u2', email: 'admin@example.com' }
      apiMock.post.mockResolvedValue(changed)
      await openLink()
      await confirm()

      expect(clearSession).not.toHaveBeenCalled()
      expect(logout).not.toHaveBeenCalled()
      expect(alertText()).toContain('still signed in as admin@example.com')
      expect(page.text()).toContain('Dashboard')

      await page.findAll('button').find(b => b.text() === 'Log out and go to login')!.trigger('click')
      expect(logout).toHaveBeenCalledTimes(1)
    })

    // This tab learns about a login in another tab only when it loads the account again
    it('keeps the account that another tab switched to', async () => {
      user.value = { id: 'u1', email: 'old@example.com' }
      apiMock.post.mockResolvedValue(changed)
      await openLink()
      initialize.mockImplementation(async () => {
        user.value = { id: 'u2', email: 'admin@example.com' }
      })
      await confirm()

      expect(clearSession).not.toHaveBeenCalled()
      expect(alertText()).toContain('still signed in as admin@example.com')
    })

    it('ends the session when another tab logged in to the changed account', async () => {
      apiMock.post.mockResolvedValue(changed)
      await openLink()
      initialize.mockImplementation(async () => {
        user.value = { id: 'u1', email: 'old@example.com' }
      })
      await confirm()

      expect(clearSession).toHaveBeenCalledTimes(1)
    })
  })

  it('calls the link invalid when the backend says so', async () => {
    apiMock.post.mockRejectedValue(refused('Invalid or expired'))
    await openLink()
    await confirm()

    expect(alertText()).toContain('This link is invalid or has expired')
    expect(confirmButton()).toBeUndefined()
  })

  it.each([
    ['there is no connection', noConnection, 'Check your connection'],
    ['there were too many attempts', tooManyAttempts, 'Wait up to 15 minutes'],
  ])('does not call the link invalid when %s, and lets people try again', async (_, failure, text) => {
    apiMock.post.mockRejectedValueOnce(failure()).mockResolvedValue({ success: true })
    await openLink()
    await confirm()

    expect(alertText()).toContain(text)
    expect(page.text()).not.toMatch(/invalid|expired/i)
    expect(page.text()).not.toMatch(technical)

    await confirm()
    expect(alertText()).toContain('Email updated')
  })

  it('explains a missing token instead of showing a button that does nothing', async () => {
    await openLink({})

    expect(alertText()).toContain('Part of this link is missing')
    expect(confirmButton()).toBeUndefined()
  })
})
