import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { defineComponent, h, onMounted } from 'vue'

import GroupPage from './index.vue'
import SectionHeader from '~/components/groups/SectionHeader.vue'
import { apiMock } from '~/composables/api/base.mock'
import { i18n } from '~/tests/i18n'

const tabMounted = vi.hoisted(() => vi.fn())

vi.mock('~/composables/api/base', () => ({ default: () => apiMock }))
vi.mock('vue-i18n', async importOriginal => ({
  ...(await importOriginal<object>()),
  useI18n: () => i18n.global,
}))
vi.mock('~/composables/utils/useNotifications', () => ({
  default: () => ({ showError: vi.fn(), showSuccess: vi.fn() }),
}))
vi.mock('#app/composables/router', () => ({
  useRoute: () => ({ params: { id: 'g1' }, query: {} }),
}))
vi.mock('#app/composables/head', () => ({ useHead: vi.fn() }))
vi.mock('~/components/groups/ExpensesTab.vue', () => ({
  default: defineComponent({
    setup() {
      onMounted(tabMounted)
      return () => h('div', { 'data-test': 'expenses-tab' })
    },
  }),
}))

const group = { id: 'g1', name: 'Home', status: 'active', useAliases: false }

const mountPage = () => mount(GroupPage, {
  global: {
    mocks: { $t: i18n.global.t },
    stubs: {
      GroupsSectionHeader: true,
      GroupsTabsNav: true,
      UiLoadingSpinner: true,
      UAlert: true,
      UiEmptyState: { template: '<div><slot name="action" /></div>' },
      UButton: { template: '<button><slot /></button>' },
    },
  },
})

describe('group page', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    apiMock.get.mockResolvedValue({ success: true, data: group })
  })

  it('mounts the expenses tab once, so its data is requested once', async () => {
    mountPage()
    await flushPromises()

    expect(tabMounted).toHaveBeenCalledTimes(1)
  })

  it('keeps the tab and shows the new status after unarchiving', async () => {
    apiMock.get.mockResolvedValue({ success: true, data: { ...group, status: 'archived' } })
    const page = mountPage()
    await flushPromises()
    apiMock.post.mockResolvedValue({ success: true, data: group })
    apiMock.get.mockResolvedValue({ success: true, data: group })

    page.findComponent(SectionHeader).vm.$emit('unarchive')
    await flushPromises()

    expect(page.findComponent(SectionHeader).props('group')).toMatchObject({ status: 'active' })
    expect(tabMounted).toHaveBeenCalledTimes(1)
  })

  it('shows the tab after a successful retry', async () => {
    apiMock.get.mockRejectedValueOnce(new Error('offline'))
    const page = mountPage()
    await flushPromises()
    expect(page.find('[data-test="expenses-tab"]').exists()).toBe(false)

    await page.find('button').trigger('click')
    await flushPromises()

    expect(page.find('[data-test="expenses-tab"]').exists()).toBe(true)
  })
})
