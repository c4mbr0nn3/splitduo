import { describe, it, expect, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { h } from 'vue'
import UApp from '@nuxt/ui/components/App.vue'

import AdminAiPage from '~/pages/admin/ai/index.vue'
import { apiMock } from '~/composables/api/base.mock'
import { i18n } from '~/tests/i18n'

vi.mock('#app/composables/head', async importOriginal => ({ ...(await importOriginal<object>()), useHead: () => {} }))
vi.mock('~/composables/api/base', () => ({ default: () => apiMock }))
vi.mock('vue-i18n', async importOriginal => ({
  ...(await importOriginal<object>()),
  useI18n: () => i18n.global,
}))
vi.mock('#app/nuxt', async (importOriginal) => {
  const config = { app: { baseURL: '/' }, public: { apiBaseUrl: '/api/v1' } }
  return {
    ...(await importOriginal<object>()),
    useNuxtApp: () => ({ $config: config, $i18n: i18n.global, runWithContext: (fn: () => unknown) => fn() }),
    useRuntimeConfig: () => config,
  }
})

const usage = {
  id: 'u1', userId: 'me', userDisplayName: 'Ann', requestedAt: Date.UTC(2026, 7, 15, 12) / 1000,
  success: true, totalTokens: 54321, latencyMs: 2500,
}

const responses = (url: string): unknown => {
  if (url.includes('summary')) return { totalCalls: 200, failedCalls: 1, successRate: 0.995, totalTokens: 1234567, avgLatencyMs: 1500 }
  if (url.includes('config')) return { enabled: true, model: 'm', baseUrlHost: 'h' }
  return []
}

describe('admin AI usage page', () => {
  it('writes figures and dates in the app language', async () => {
    apiMock.get.mockImplementation(async (url: string) => ({ success: true, data: responses(url) }))
    apiMock.getPaginated.mockResolvedValue({ success: true, data: [usage], pagination: { page: 1, limit: 20, total: 1, totalPages: 1 } })

    const page = mount(() => h(UApp, null, { default: () => h(AdminAiPage) }), {
      global: { mocks: { $t: i18n.global.t } },
    })
    await flushPromises()
    await vi.dynamicImportSettled()
    await flushPromises()

    const text = page.text()
    for (const italian of ['1.234.567', '54.321', '99,5%', '1,5s', '2,5s', '15 ago 2026']) {
      expect.soft(text).toContain(italian)
    }
    page.unmount()
  })
})
