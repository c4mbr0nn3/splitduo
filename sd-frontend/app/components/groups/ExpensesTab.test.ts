import { describe, it, expect, vi } from 'vitest'
import { flushPromises, shallowMount } from '@vue/test-utils'

import ExpenseCard from './ExpenseCard.vue'
import ExpenseFilterCard from './ExpenseFilterCard.vue'
import ExpensesTab from './ExpensesTab.vue'
import UserBalanceCard from './UserBalanceCard.vue'
import { apiMock } from '~/composables/api/base.mock'
import { i18n } from '~/tests/i18n'

vi.mock('~/composables/api/base', () => ({ default: () => apiMock }))
vi.mock('vue-i18n', async importOriginal => ({
  ...(await importOriginal<object>()),
  useI18n: () => i18n.global,
}))
vi.mock('~/composables/utils/useNotifications', () => ({
  default: () => ({ showError: vi.fn(), showSuccess: vi.fn() }),
}))
vi.mock('~/composables/auth/useAuth', async () => {
  const { ref } = await import('vue')
  return { default: () => ({ user: ref({ id: 'me' }) }) }
})

describe('ExpensesTab', () => {
  it('filters by category id, so the API understands it in every language', async () => {
    apiMock.get.mockImplementation(async (url: string) => ({
      success: true,
      data: url === '/categories' ? [{ id: 10, name: 'Housing' }] : null,
    }))
    apiMock.getPaginated.mockResolvedValue({ success: true, data: [] })
    const tab = shallowMount(ExpensesTab, {
      props: { groupId: 'g1' },
      global: { mocks: { $t: i18n.global.t } },
    })
    await flushPromises()
    const filterCard = tab.findComponent(ExpenseFilterCard)
    const housing = filterCard.props('categoryOptions').find(option => option.label === 'Casa')

    filterCard.vm.$emit('update:filters', { category: housing?.value })
    filterCard.vm.$emit('apply')
    await flushPromises()

    expect(apiMock.getPaginated).toHaveBeenLastCalledWith(
      '/groups/g1/expenses',
      expect.objectContaining({ category: '10' }),
    )
  })

  it('takes a deleted expense of a former member out of "Who paid" and the group total', async () => {
    let totalAmount = 150
    const me = { id: 'me', firstName: 'Ada', lastName: 'L' }
    const responses: Record<string, () => unknown> = {
      '/groups/g1': () => ({ id: 'g1', useAliases: false }),
      '/groups/g1/balances/summary': () => ({
        balances: [{ userId: 'me', user: me, balance: 0, expensePaid: 100, expenseShare: 100 }],
      }),
      '/groups/g1/stats': () => ({ totalAmount }),
    }
    apiMock.get.mockImplementation(async (url: string) => ({ success: true, data: responses[url]?.() ?? null }))
    apiMock.getPaginated.mockResolvedValue({ success: true, data: [{ id: 'e1', paidByUserId: 'gone' }] })
    const tab = shallowMount(ExpensesTab, {
      props: { groupId: 'g1' },
      global: { mocks: { $t: i18n.global.t }, stubs: { UCard: { template: '<div><slot /></div>' } } },
    })
    await vi.waitFor(() => expect(tab.findComponent(ExpenseCard).exists()).toBe(true))
    const balanceCard = tab.findComponent(UserBalanceCard)
    expect(balanceCard.props('groupTotal')).toBe(150)

    totalAmount = 100
    tab.findComponent(ExpenseCard).vm.$emit('expense-deleted', 'e1')
    await flushPromises()

    expect(balanceCard.props('groupTotal')).toBe(100)
    expect(balanceCard.props('payers')?.map(payer => payer.key)).toEqual(['me'])
  })
})
