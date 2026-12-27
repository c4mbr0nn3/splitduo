import { describe, it, expect, vi } from 'vitest'
import { mount } from '@vue/test-utils'

import AliasMembersList from './AliasMembersList.vue'
import type { Alias, Group } from '~/types/domain'

vi.mock('vue-i18n', () => ({ useI18n: () => ({ t: (key: string) => key }) }))
vi.mock('~/composables/resources/useGroups', () => ({ default: () => ({ changeMemberRole: vi.fn() }) }))
vi.mock('~/composables/resources/useGroupPeople', () => ({ default: () => ({ personSlot: () => 0 }) }))
vi.mock('~/composables/resources/useGroupAccess', () => ({ default: () => ({ canWrite: true }) }))
vi.mock('~/composables/utils/useModal', () => ({ default: () => ({ warning: vi.fn() }) }))

const members = ['Alice', 'Bob', 'Carol', 'Dan', 'Eve'].map(firstName => ({ id: firstName, firstName, role: 'member' }))

const alias = (id: string, isSingleton: boolean, ...memberIds: string[]) =>
  ({ id, name: id, isSingleton, members: memberIds.map(memberId => ({ id: memberId })) }) as unknown as Alias

// Eve is in no subgroup
const aliases = [alias('solo-alice', true, 'Alice'), alias('solo-bob', true, 'Bob'), alias('couple', false, 'Carol', 'Dan')]

// The names each subgroup's picker offers, in the order of the subgroups
const pickerOptions = (aliasSetupFinalized: boolean) => {
  const wrapper = mount(AliasMembersList, {
    props: { aliases, members, isGroupAdmin: true, group: { aliasSetupFinalized } as Group },
    global: {
      mocks: { $t: (key: string) => key },
      stubs: {
        UAlert: true,
        UCard: { template: '<div><slot /></div>' },
        UFormField: { template: '<div><slot /></div>' },
        USelect: { props: ['items'], template: '<div class="picker">{{ items.map(item => item.label).join() }}</div>' },
        GroupsMembersRow: true,
        UiButtonDropdown: true,
        UserAvatar: true,
      },
    },
  })
  return wrapper.findAll('.picker').map(picker => picker.text())
}

describe('AliasMembersList picker', () => {
  it('also offers people from other one-person subgroups before setup is finalized', () => {
    expect(pickerOptions(false)).toEqual(['Bob,Eve', 'Alice,Eve', 'Alice,Bob,Eve'])
  })

  it('offers only people without a subgroup once setup is finalized', () => {
    expect(pickerOptions(true)).toEqual(['Eve', 'Eve', 'Eve'])
  })
})
