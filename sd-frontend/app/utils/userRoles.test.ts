import { describe, it, expect } from 'vitest'
import { UserRole } from './userRoles'

describe('userRoles', () => {
  describe('UserRole enum', () => {
    it('maps BASE_USER to 1', () => {
      expect(UserRole.BASE_USER).toBe(1)
    })

    it('maps SYSTEM_ADMIN to 2', () => {
      expect(UserRole.SYSTEM_ADMIN).toBe(2)
    })
  })
})
