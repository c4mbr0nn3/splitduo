import { createEnum } from './enumUtils'
import type { EnumResult, EnumDefinition } from './enumUtils'

// Labels are translation keys
const userRoleDefinition = {
  BASE_USER: {
    value: 1,
    label: 'admin.user',
  },
  SYSTEM_ADMIN: {
    value: 2,
    label: 'admin.admin',
  },
} as const satisfies EnumDefinition

export type UserRoleDefinition = typeof userRoleDefinition

export const UserRole: EnumResult<UserRoleDefinition> = createEnum(userRoleDefinition)
