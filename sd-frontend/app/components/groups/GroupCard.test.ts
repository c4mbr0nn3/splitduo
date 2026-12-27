import { describe, it, expect, vi, beforeEach } from 'vitest'
import { mount } from '@vue/test-utils'
import { nextTick } from 'vue'

import GroupCard from './GroupCard.vue'
import type { Group } from '~/types/domain'

// GroupCard calls useI18n() in its script and uses $t() in its template; mock
// the module so `t` returns the message key and mock $t for the template.
const tMock = vi.hoisted(() => vi.fn((key: string) => key))

vi.mock('vue-i18n', () => ({
  useI18n: () => ({ t: tMock }),
}))

const group = (overrides: Partial<Group> = {}): Group => ({
  id: 'group-1',
  name: 'Trip to Rome',
  createdByUserId: 'user-1',
  memberCount: 2,
  createdAt: 0,
  updatedAt: 0,
  netBalance: 0,
  useAliases: false,
  aliasSetupFinalized: false,
  status: 'active',
  ...overrides,
})

function mountCard(props: Record<string, unknown> = {}) {
  return mount(GroupCard, {
    props: { group: group(), ...props },
    global: {
      mocks: { $t: (key: string) => key },
    },
  })
}

// The dropdown content teleports to document.body and is not removed between
// tests; clear it so assertions only see the current dropdown.
beforeEach(() => {
  document.body.innerHTML = ''
})

describe('GroupCard', () => {
  it('renders the archived badge on archived groups', () => {
    const wrapper = mountCard({ group: group({ status: 'archived', archivedAt: 123 }) })

    expect(wrapper.text()).toContain('groups.archivedBadge')
  })

  it('offers Unarchive instead of Edit in the kebab menu of archived groups', async () => {
    const wrapper = mountCard({ group: group({ status: 'archived', archivedAt: 123 }) })

    await wrapper.find('button').trigger('click')
    await nextTick()

    // UDropdownMenu teleports its content to document.body
    expect(document.body.innerHTML).toContain('groups.unarchive')
    expect(document.body.innerHTML).not.toContain('groups.edit')
  })

  it('warns about unsettled balances on archived groups only', () => {
    const active = mountCard({ group: group({ netBalance: -10 }) })
    const archived = mountCard({ group: group({ netBalance: -10, status: 'archived' }) })

    expect(active.text()).not.toContain('groups.unsettledWarning')
    expect(archived.text()).toContain('groups.unsettledWarning')
  })

  it('keeps the menu button outside the link, so both work by keyboard', () => {
    expect(mountCard().find('a button').exists()).toBe(false)
  })
})
