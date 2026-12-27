import { beforeEach, describe, expect, it, vi } from 'vitest'
import { nextTick, ref } from 'vue'

import authPlugin from '~/plugins/auth.client'
import { navigateTo } from '#app/composables/router'
import type { useNuxtApp } from '#app/nuxt'

const user = ref<{ id: string } | null>(null)
const route = vi.hoisted(() => ({ path: '/', meta: {} as { layout?: string } }))

vi.mock('~/composables/auth/useAuth', () => ({ default: () => ({ user, initialize: async () => {} }) }))
vi.mock('~/composables/resources/useUserSettings', () => ({ default: () => ({ syncFromUser: () => {} }) }))
vi.mock('#app/composables/router', () => ({ useRoute: () => route, navigateTo: vi.fn() }))

const endSessionOn = async (path: string, meta: { layout?: string }) => {
  Object.assign(route, { path, meta })
  user.value = { id: 'u1' }
  await authPlugin({} as ReturnType<typeof useNuxtApp>)
  user.value = null
  await nextTick()
}

describe('auth plugin, when the session ends', () => {
  beforeEach(() => vi.clearAllMocks())

  it('goes to login from a page that needs an account', async () => {
    await endSessionOn('/groups', {})

    expect(navigateTo).toHaveBeenCalledWith('/')
  })

  it('stays on a page that works signed out, so its message can be read', async () => {
    await endSessionOn('/confirm-email-change', { layout: 'auth' })

    expect(navigateTo).not.toHaveBeenCalled()
  })
})
