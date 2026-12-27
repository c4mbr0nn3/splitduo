import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { DOMWrapper, flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { h } from 'vue'
import UApp from '@nuxt/ui/components/App.vue'

import ChangePasswordModal from './ChangePasswordModal.vue'
import { apiMock } from '~/composables/api/base.mock'
import { noConnection, refused, technical, tooManyAttempts } from '~/tests/apiFailures'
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

let modal: VueWrapper
// The dialog is rendered outside the component
const body = new DOMWrapper(document.body)

const changePassword = async () => {
  await body.get('input[autocomplete="current-password"]').setValue('not-my-password')
  for (const input of body.findAll('input[autocomplete="new-password"]')) await input.setValue('StrongPass1!')
  await body.findAll('button').find(b => b.text() === 'Change Password')!.trigger('click')
  await flushPromises()
}

describe('ChangePasswordModal', () => {
  beforeEach(async () => {
    vi.clearAllMocks()
    i18n.global.locale.value = 'en'
    modal = mount(() => h(UApp, null, { default: () => h(ChangePasswordModal, { open: true }) }), {
      attachTo: document.body,
      global: { mocks: { $t: i18n.global.t } },
    })
    await flushPromises()
  })
  afterEach(() => modal.unmount())

  it.each([
    ['a wrong current password', () => refused('Current password is incorrect'), 'Current password is incorrect'],
    ['no connection', noConnection, 'Check your connection'],
    ['too many attempts', tooManyAttempts, 'Wait up to 15 minutes'],
  ])('explains %s in the form and in a toast', async (_, failure, text) => {
    apiMock.put.mockRejectedValue(failure())
    await changePassword()

    expect(body.get('[role="dialog"]').text()).toContain(text)
    expect(showError).toHaveBeenCalledWith(expect.stringContaining(text))
    expect(showError).not.toHaveBeenCalledWith(expect.stringMatching(technical))
    expect(apiMock.put).toHaveBeenCalledTimes(1)
  })
})
