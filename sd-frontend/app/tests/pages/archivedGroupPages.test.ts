// Page-level tests live outside app/pages, where Nuxt would turn them into routes.
import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { mount, flushPromises, type VueWrapper } from '@vue/test-utils'
import { h, type Component } from 'vue'
import UApp from '@nuxt/ui/components/App.vue'

import GroupEditPage from '~/pages/groups/[id]/edit.vue'
import ExpenseEditPage from '~/pages/groups/[id]/expenses/[expenseId]/edit.vue'
import MembersPage from '~/pages/groups/[id]/members.vue'
import SettlePage from '~/pages/groups/[id]/settle/index.vue'
import RecurringPage from '~/pages/groups/[id]/recurring/index.vue'
import { apiMock } from '~/composables/api/base.mock'

vi.mock('#app/composables/head', async importOriginal => ({ ...(await importOriginal<object>()), useHead: () => {} }))
vi.mock('~/composables/api/base', () => ({ default: () => apiMock }))
vi.mock('vue-i18n', () => ({ useI18n: () => ({ t: (key: string) => key }) }))
vi.mock('~/composables/utils/useNotifications', () => ({
  default: () => ({ showError: vi.fn(), showSuccess: vi.fn() }),
}))
vi.mock('~/composables/auth/useAuth', async () => {
  const { ref } = await import('vue')
  return { default: () => ({ user: ref({ id: 'me' }) }) }
})
// Links and avatars read app.baseURL, which the shared runtime stub leaves out
vi.mock('#app/nuxt', async (importOriginal) => {
  const config = { app: { baseURL: '/' }, public: { apiBaseUrl: '/api/v1' } }
  return {
    ...(await importOriginal<object>()),
    useNuxtApp: () => ({
      $config: config,
      $i18n: { locale: { value: 'en' } },
      runWithContext: (fn: () => unknown) => fn(),
    }),
    useRuntimeConfig: () => config,
  }
})
vi.mock('#app/composables/router', async importOriginal => ({
  ...(await importOriginal<object>()),
  navigateTo: vi.fn(),
  useRoute: () => ({ path: '/', query: {}, params: { id: 'g1', expenseId: 'e1' }, meta: {} }),
  useRouter: () => ({
    back: vi.fn(),
    push: vi.fn(),
    replace: vi.fn(),
    resolve: () => ({ href: '' }),
    afterEach: vi.fn(() => () => {}),
    beforeEach: vi.fn(() => () => {}),
    currentRoute: { value: { path: '/' } },
    options: { history: { state: { back: null } } },
  }),
}))

const member = (userId: string, role = 'member') => ({
  id: userId,
  userId,
  role,
  firstName: userId,
  email: `${userId}@localhost`,
  user: { id: userId, firstName: userId, lastName: 'X' },
})

let groupStatus: 'active' | 'archived' = 'active'
let expenseSplits = [{ userId: 'me', splitAmount: 30 }]

const responses = (url: string): unknown => {
  if (url === '/groups/g1') {
    return { id: 'g1', name: 'Trip', description: 'Rome', status: groupStatus, useAliases: false }
  }
  if (url === '/groups/g1/members') return [member('me', 'admin'), member('bob')]
  if (url.endsWith('/expenses/e1')) {
    return { id: 'e1', groupId: 'g1', title: 'Dinner', amount: 30, paidByUserId: 'me', expenseDate: '2026-01-15', splits: expenseSplits }
  }
  return []
}

let wrapper: VueWrapper

const mountPage = async (page: Component) => {
  // UApp provides the tooltip context in the running app
  wrapper = mount(() => h(UApp, null, { default: () => h(page) }), { global: { mocks: { $t: (key: string) => key } }, attachTo: document.body })
  // Pages and forms chain several delayed requests: give each round time to start the next
  for (let round = 0; round < 6; round++) {
    await new Promise(resolve => setTimeout(resolve, 30))
    await flushPromises()
    await vi.dynamicImportSettled()
  }
  return wrapper
}

const inputValues = () => wrapper.findAll('input, textarea').map(i => (i.element as HTMLInputElement).value)

beforeEach(() => {
  groupStatus = 'active'
  expenseSplits = [{ userId: 'me', splitAmount: 30 }]
  apiMock.get.mockImplementation(async (url: string) => {
    await new Promise(resolve => setTimeout(resolve, 20))
    return { success: true, data: responses(url) }
  })
  apiMock.getPaginated.mockResolvedValue({ success: true, data: [] })
})

afterEach(() => wrapper.unmount())

describe('group edit page', () => {
  it('prefills the form of an active group once it has loaded', async () => {
    await mountPage(GroupEditPage)

    expect(inputValues()).toEqual(expect.arrayContaining(['Trip', 'Rome']))
  })
})

describe('expense page', () => {
  const dateSegments = () => wrapper.findAll('[data-segment="day"]')

  it('offers saving in an active group', async () => {
    await mountPage(ExpenseEditPage)

    expect(wrapper.find('button[type="submit"]').exists()).toBe(true)
    expect(dateSegments()[0]!.attributes('data-disabled')).toBeUndefined()
  })

  it('is view-only in an archived group, date included', async () => {
    groupStatus = 'archived'

    await mountPage(ExpenseEditPage)

    expect(wrapper.find('button[type="submit"]').exists()).toBe(false)
    expect(dateSegments()[0]!.attributes('data-disabled')).toBeDefined()
  })

  it('shows the stored splits of an archived group, a departed member included', async () => {
    groupStatus = 'archived'
    expenseSplits = [{ userId: 'me', splitAmount: 10 }, { userId: 'gone', splitAmount: 20 }]

    await mountPage(ExpenseEditPage)

    expect(inputValues()).toEqual(expect.arrayContaining(['10.00', '20.00']))
    expect(wrapper.text()).toContain('expenses.splitsBalanced')
    expect(wrapper.text()).not.toContain('recurring.orphanedSplitsRedistributed')
  })

  it('still redistributes a departed member\'s split when editing an active group', async () => {
    expenseSplits = [{ userId: 'me', splitAmount: 10 }, { userId: 'gone', splitAmount: 20 }]

    await mountPage(ExpenseEditPage)

    expect(wrapper.text()).toContain('recurring.orphanedSplitsRedistributed')
  })
})

describe.each([
  ['members page', MembersPage, 'groups.invite'],
  ['settle page', SettlePage, 'settle.recordSettlement'],
  ['recurring page', RecurringPage, 'recurring.newTemplate'],
])('%s', (_name, page, writeControl) => {
  it('offers its write controls in an active group', async () => {
    await mountPage(page)

    expect(wrapper.text()).toContain(writeControl)
  })

  it('hides its write controls in an archived group', async () => {
    groupStatus = 'archived'

    await mountPage(page)

    expect(wrapper.text()).not.toContain(writeControl)
  })
})
