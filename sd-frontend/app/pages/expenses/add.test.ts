import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { ref } from 'vue'

import AddExpensePage from './add.vue'
import { apiMock } from '~/composables/api/base.mock'
import { i18n } from '~/tests/i18n'

const route = vi.hoisted(() => ({ params: {}, query: {} as Record<string, string> }))
const navigateTo = vi.hoisted(() => vi.fn())

vi.mock('~/composables/api/base', () => ({ default: () => apiMock }))
vi.mock('vue-i18n', async importOriginal => ({
  ...(await importOriginal<object>()),
  useI18n: () => i18n.global,
}))
vi.mock('~/composables/utils/useNotifications', () => ({
  default: () => ({ showError: vi.fn(), showSuccess: vi.fn() }),
}))
vi.mock('~/composables/auth/useAuth', () => ({ default: () => ({ user: ref({ id: 'u2' }) }) }))
vi.mock('~/utils/imageCompression', () => ({ compressImageForUpload: async (file: File) => file }))
vi.mock('#app/composables/router', async importOriginal => ({
  ...(await importOriginal<object>()),
  useRoute: () => route,
  useRouter: () => ({ afterEach: () => () => {}, options: { history: { state: {} } } }),
  navigateTo,
}))
vi.mock('#app/composables/head', () => ({ useHead: vi.fn() }))

const member = (userId: string, firstName: string) => ({ userId, user: { firstName, lastName: 'X' } })

const responses: Record<string, unknown> = {
  '/groups': [{ id: 'g1', name: 'Home', status: 'active', useAliases: false }],
  '/groups/g1': { id: 'g1', name: 'Home', status: 'active', useAliases: false },
  '/groups/g1/members': [member('u1', 'Alice'), member('u2', 'Bob')],
}

// What a receipt scan passes on to the page
const scannedQuery = {
  groupId: 'g1', title: 'Lunch', amount: '40', description: 'Two menus', expenseDate: '2026-01-02', categoryId: '1', paymentModeId: '1',
}

let page: VueWrapper

const mountPage = async () => {
  page = mount(AddExpensePage, {
    attachTo: document.body,
    global: {
      mocks: { $t: i18n.global.t },
      stubs: { UTooltip: { template: '<div><slot /></div>' }, UserAvatar: true, UiReceiptPreviewModal: true },
    },
  })
  await flushPromises()
}

const inputWith = (placeholderKey: string) =>
  page.find<HTMLInputElement>(`input[placeholder="${i18n.global.t(placeholderKey)}"]`)

const pressAddMore = async () => {
  await page.findAll('button').find(b => b.text() === i18n.global.t('expenses.addAndAddMore'))!.trigger('click')
  await flushPromises()
}

const selectReceipt = async (name: string) => {
  const input = page.find('input[type="file"]')
  Object.defineProperty(input.element, 'files', { value: [new File(['x'], name)], configurable: true })
  await input.trigger('change')
}

const postsTo = (path: string) => apiMock.post.mock.calls.filter(([url]) => url === path)

describe('add expense page', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    route.query = { ...scannedQuery }
    apiMock.get.mockImplementation(async (url: string) => ({ success: true, data: responses[url] ?? [] }))
    let created = 0
    apiMock.post.mockImplementation(async (url: string) => ({
      success: true,
      data: { id: url === '/groups/g1/expenses' ? `e${++created}` : 'file' },
    }))
  })

  afterEach(() => page.unmount())

  it('starts the next expense blank after a scanned one', async () => {
    await mountPage()
    expect(inputWith('expenses.enterTitle').element.value).toBe('Lunch')

    await pressAddMore()

    expect(postsTo('/groups/g1/expenses')).toHaveLength(1)
    expect(inputWith('expenses.enterTitle').element.value).toBe('')
    expect(inputWith('expenses.enterAmount').element.value).toBe('')
    expect(page.find('textarea').exists()).toBe(false)
    expect(navigateTo).not.toHaveBeenCalled()
  })

  it('saves a second expense with the default payer and split, and without the first receipt', async () => {
    await mountPage()
    await selectReceipt('lunch.pdf')
    await pressAddMore()

    await inputWith('expenses.enterTitle').setValue('Taxi')
    await inputWith('expenses.enterAmount').setValue('10')
    const [, category, paymentMode] = page.findAllComponents({ name: 'USelect' })
    category!.vm.$emit('update:modelValue', 2)
    paymentMode!.vm.$emit('update:modelValue', 3)
    await pressAddMore()

    expect(postsTo('/groups/g1/expenses')[1]![1]).toMatchObject({
      title: 'Taxi',
      description: null,
      expenseDate: new Date().toISOString().split('T')[0],
      paidByUserId: 'u2',
      splits: [{ userId: 'u1', splitAmount: 5 }, { userId: 'u2', splitAmount: 5 }],
    })
    expect(postsTo('/groups/g1/expenses/e1/attachments')).toHaveLength(1)
    expect(postsTo('/groups/g1/expenses/e2/attachments')).toHaveLength(0)
  })

  it('keeps everything typed and the receipts when saving fails', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {})
    await mountPage()
    await selectReceipt('lunch.pdf')
    apiMock.post.mockRejectedValueOnce(new Error('offline'))

    await pressAddMore()

    expect(inputWith('expenses.enterTitle').element.value).toBe('Lunch')
    expect(page.find('textarea').element.value).toBe('Two menus')
    expect(page.text()).toContain('lunch.pdf')

    await pressAddMore()
    expect(postsTo('/groups/g1/expenses/e1/attachments')).toHaveLength(1)
  })
})
