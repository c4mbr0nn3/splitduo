import { describe, it, expect, vi } from 'vitest'
import { mount } from '@vue/test-utils'

import StatsCategoryChart from './StatsCategoryChart.vue'
import { apiMock } from '~/composables/api/base.mock'
import { i18n } from '~/tests/i18n'

vi.mock('~/composables/api/base', () => ({ default: () => apiMock }))
vi.mock('vue-i18n', async importOriginal => ({
  ...(await importOriginal<object>()),
  useI18n: () => i18n.global,
}))
vi.mock('~/composables/utils/useNotifications', () => ({ default: () => ({ showError: vi.fn() }) }))

describe('StatsCategoryChart', () => {
  it('names categories in the app language, and an unknown one as the API does', () => {
    apiMock.get.mockResolvedValue({ success: true, data: [] })

    const chart = mount(StatsCategoryChart, {
      props: {
        categoryBreakdown: [
          { categoryId: 10, categoryName: 'Housing', amount: 30, count: 1 },
          { categoryId: 99, categoryName: 'Added later', amount: 10, count: 1 },
        ],
      },
      global: { mocks: { $t: i18n.global.t } },
    })

    const rows = chart.findAll('li').map(row => row.text())
    expect(rows[0]).toContain('Casa')
    expect(rows[1]).toContain('Added later')
  })
})
