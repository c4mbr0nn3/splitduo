import { describe, it, expect, vi } from 'vitest'
import { mount } from '@vue/test-utils'
import { nextTick } from 'vue'

import ReadOnlyGate from './ReadOnlyGate.vue'
import { useRememberGroupStatus } from '~/composables/resources/useGroupAccess'
import type { Group } from '~/types/domain'

vi.mock('vue-i18n', () => ({ useI18n: () => ({ t: (key: string) => key }) }))

const mountGate = () => mount(ReadOnlyGate, {
  props: { groupId: 'group-1' },
  slots: { default: '<form>write form</form>' },
  global: {
    mocks: { $t: (key: string) => key },
    stubs: { UiEmptyState: { props: ['title'], template: '<div>{{ title }}</div>' } },
  },
})

describe('ReadOnlyGate', () => {
  it('replaces the write form with a notice once the group is archived', async () => {
    const wrapper = mountGate()

    useRememberGroupStatus()({ id: 'group-1', status: 'archived' } as Group)
    await nextTick()

    expect(wrapper.text()).toBe('groups.readOnlyTitle')
    expect(wrapper.find('form').exists()).toBe(false)
  })

  it('shows the write form of an active group', () => {
    useRememberGroupStatus()({ id: 'group-1', status: 'active' } as Group)

    expect(mountGate().find('form').exists()).toBe(true)
  })
})
