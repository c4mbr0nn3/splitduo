import { describe, it, expect, vi } from 'vitest'
import { mount } from '@vue/test-utils'
import { nextTick } from 'vue'

import UserForm from './UserForm.vue'
import { i18n } from '~/tests/i18n'

vi.mock('vue-i18n', async importOriginal => ({
  ...(await importOriginal<object>()),
  useI18n: () => i18n.global,
}))

describe('UserForm', () => {
  it('names the roles in the app language, also after a switch', async () => {
    const form = mount(UserForm, {
      props: { submitLabel: 'Save', initialData: { firstName: 'Ann', lastName: 'Lee', globalRoleId: 2 } },
      global: { mocks: { $t: i18n.global.t } },
    })
    const selectedRole = () => form.get('[role="combobox"]').text()
    expect(selectedRole()).toBe('Amministratore')

    i18n.global.locale.value = 'en'
    await nextTick()

    expect(selectedRole()).toBe('Admin')
  })
})
