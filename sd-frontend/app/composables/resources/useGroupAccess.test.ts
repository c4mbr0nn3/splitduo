import { describe, it, expect, vi, beforeEach } from 'vitest'

import useGroupAccess from './useGroupAccess'
import useGroups from './useGroups'
import { apiMock } from '~/composables/api/base.mock'
import type { Group } from '~/types/domain'

vi.mock('~/composables/api/base', () => ({ default: () => apiMock }))
vi.mock('vue-i18n', () => ({ useI18n: () => ({ t: (key: string) => key }) }))
vi.mock('~/composables/utils/useNotifications', () => ({
  default: () => ({ showError: vi.fn(), showSuccess: vi.fn() }),
}))

const group = (status: Group['status']) => ({ id: 'group-1', status }) as Group

describe('useGroupAccess', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('allows nothing and claims nothing before the group is loaded', () => {
    const { canWrite, isReadOnly } = useGroupAccess('group-1')

    expect(canWrite.value).toBe(false)
    expect(isReadOnly.value).toBe(false)
  })

  it('follows archive and unarchive done through another useGroups instance', async () => {
    apiMock.get.mockResolvedValue({ success: true, data: group('active') })
    apiMock.post
      .mockResolvedValueOnce({ success: true, data: group('archived') })
      .mockResolvedValueOnce({ success: true, data: group('active') })
    const { canWrite, isReadOnly } = useGroupAccess('group-1')
    await useGroups().fetchGroup('group-1')
    expect(canWrite.value).toBe(true)

    await useGroups().archiveGroup('group-1')
    expect(canWrite.value).toBe(false)
    expect(isReadOnly.value).toBe(true)

    await useGroups().unarchiveGroup('group-1')
    expect(canWrite.value).toBe(true)
  })
})
