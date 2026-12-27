import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'

import AddImportPage from '~/pages/groups/[id]/imports/add.vue'
import { apiMock } from '~/composables/api/base.mock'
import { noConnection, refused, serverError, technical, tooManyAttempts } from '~/tests/apiFailures'
import { i18n } from '~/tests/i18n'

const showError = vi.hoisted(() => vi.fn())

vi.mock('~/composables/api/base', () => ({ default: () => apiMock }))
vi.mock('vue-i18n', async importOriginal => ({
  ...(await importOriginal<object>()),
  useI18n: () => i18n.global,
}))
vi.mock('~/composables/utils/useNotifications', () => ({
  default: () => ({ showError, showSuccess: vi.fn() }),
}))
vi.mock('#app/composables/head', () => ({ useHead: vi.fn() }))
vi.mock('#app/composables/router', async importOriginal => ({
  ...(await importOriginal<object>()),
  useRoute: () => ({ path: '/', params: { id: 'g1' }, query: {}, meta: {} }),
  useRouter: () => ({ afterEach: () => () => {}, options: { history: { state: {} } } }),
}))

let page: VueWrapper

const analyze = async () => {
  const input = page.get('input[type="file"]')
  Object.defineProperty(input.element, 'files', { value: [new File(['x'], 'data.csv')], configurable: true })
  await input.trigger('change')
  await flushPromises()
  await page.findAll('button').find(b => b.text() === i18n.global.t('imports.analyzeFile'))!.trigger('click')
  await flushPromises()
}

describe('add import page', () => {
  beforeEach(async () => {
    vi.clearAllMocks()
    vi.spyOn(console, 'error').mockImplementation(() => {})
    i18n.global.locale.value = 'en'
    apiMock.get.mockResolvedValue({ success: true, data: { id: 'g1', name: 'Home', status: 'active', useAliases: false } })
    apiMock.getPaginated.mockResolvedValue({ success: true, data: [] })
    page = mount(AddImportPage, { attachTo: document.body, global: { mocks: { $t: i18n.global.t } } })
    await flushPromises()
  })
  afterEach(() => {
    page.unmount()
    vi.restoreAllMocks()
  })

  it.each([
    ['there is no connection', noConnection, 'Check your connection'],
    ['there were too many attempts', tooManyAttempts, 'Wait up to 15 minutes'],
    ['the backend refuses the file', () => refused('Unexpected token at line 3'), 'Check the format and try again'],
    // The backend answers 500 for a file it cannot read
    ['the backend cannot read the file', serverError, 'Check the format and try again'],
    ['the file was imported before', () => refused('This file has already been imported', 409), 'This file has already been imported'],
    ['the group is archived', () => refused('This group is archived', 403), 'This group is archived'],
    ['the server is not available', () => refused('Bad gateway', 503), 'Something went wrong'],
  ])('says what to do when %s', async (_, failure, text) => {
    apiMock.post.mockRejectedValue(failure())
    await analyze()

    expect(page.get('[role="alert"]').text()).toContain(text)
    expect(page.text()).not.toMatch(technical)
    expect(page.text()).not.toContain('Unexpected token')
    expect(showError).not.toHaveBeenCalledWith(expect.stringMatching(technical))
  })
})
