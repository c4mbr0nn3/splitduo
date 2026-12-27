import { describe, it, expect, vi } from 'vitest'
import { mount, RouterLinkStub } from '@vue/test-utils'

import ExpenseCard from './ExpenseCard.vue'
import { useRememberGroupStatus } from '~/composables/resources/useGroupAccess'
import type { Expense, Group } from '~/types/domain'

vi.mock('vue-i18n', () => ({ useI18n: () => ({ t: (key: string) => key }) }))
vi.mock('~/composables/resources/useCategories', () => ({
  default: () => ({ getCategoryName: (id: number) => ({ 1: 'Altro', 10: 'Casa' })[id] }),
}))
vi.mock('~/composables/resources/usePaymentModes', () => ({
  default: () => ({ getPaymentModeName: (id: number) => ({ 1: 'Altro', 3: 'Contanti' })[id] }),
}))

const expense = {
  id: 'e1',
  groupId: 'group-1',
  title: 'Dinner',
  amount: 10,
  expenseDate: '2026-01-01',
  paidByUserId: 'u1',
  paidByUser: { firstName: 'Ann', lastName: 'Lee' },
  splits: [],
} as unknown as Expense

const mountCard = (status: Group['status'], overrides: Partial<Expense> = {}) => {
  useRememberGroupStatus()({ id: 'group-1', status } as Group)
  return mount(ExpenseCard, {
    props: { expense: { ...expense, ...overrides } },
    global: {
      mocks: { $t: (key: string) => key },
      // Stub only the router's link, beneath NuxtLink: a NuxtLink stub would
      // hide a card that fails to resolve the component at all.
      stubs: { RouterLink: RouterLinkStub },
    },
  })
}

describe('ExpenseCard', () => {
  it('offers the edit/delete menu in an active group', () => {
    expect(mountCard('active').find('button').exists()).toBe(true)
  })

  it('offers no menu in an archived group', () => {
    expect(mountCard('archived').find('button').exists()).toBe(false)
  })

  it.each(['active', 'archived'] as const)('links to the expense in an %s group', (status) => {
    const link = mountCard(status).findComponent(RouterLinkStub)

    expect(link.exists()).toBe(true)
    expect(link.props('to')).toBe('/groups/group-1/expenses/e1/edit')
  })

  it('does not link a settlement', () => {
    const card = mountCard('active', { expenseTypeId: 1 })

    expect(card.findComponent(RouterLinkStub).exists()).toBe(false)
    expect(card.find('a').exists()).toBe(false)
  })

  it('shows the icon of the category when its name is translated', () => {
    const card = mountCard('active', { categoryId: 10 })

    expect(card.text()).toContain('Casa')
    expect(card.findAllComponents({ name: 'UIcon' }).map(icon => icon.props('name'))).toContain('i-lucide-house')
  })

  it('names the payment mode', () => {
    expect(mountCard('active', { paymentModeId: 3 }).text()).toContain('Contanti')
  })

  it('leaves out the payment mode "Other" when its name is translated', () => {
    expect(mountCard('active', { categoryId: 10, paymentModeId: 1 }).text()).not.toContain('Altro')
  })
})
