import type { User, ImportStatus, UserStats, UpdateUserRequest, ChangePasswordRequest, ChangeEmailRequest } from '~/types/domain'

export default function useUsers() {
  const api = useApi()
  const { t } = useI18n()
  const { showError, showSuccess } = useNotifications()

  const users = ref<User[]>([])
  const currentUser = ref<User | null>(null)
  const userImports = ref<ImportStatus[]>([])
  const userStats = ref<UserStats | null>(null)
  const isLoading = ref(false)

  // Get all users (admin only)
  const fetchUsers = async () => {
    isLoading.value = true
    try {
      const response = await api.get<User[]>('/users')
      if (response.success && response.data) {
        users.value = response.data
      }
    }
    catch (error: unknown) {
      showError(t('toasts.users.loadFailed'))
      throw error
    }
    finally {
      isLoading.value = false
    }
  }

  // Get current user profile
  const fetchCurrentUser = async () => {
    isLoading.value = true
    try {
      const response = await api.get<User>('/users/me')
      if (response.success && response.data) {
        currentUser.value = response.data
        return response.data
      }
    }
    catch (error: unknown) {
      showError(t('toasts.users.profileLoadFailed'))
      throw error
    }
    finally {
      isLoading.value = false
    }
  }

  // Update current user profile
  const updateCurrentUser = async (userData: UpdateUserRequest) => {
    try {
      const response = await api.put<User>('/users/me', userData)
      if (response.success && response.data) {
        currentUser.value = response.data
        showSuccess(t('toasts.users.profileUpdated'))
        return response.data
      }
    }
    catch (error: unknown) {
      showError(t('toasts.users.profileUpdateFailed'))
      throw error
    }
  }

  // Change password
  const changePassword = async (passwordData: ChangePasswordRequest) => {
    try {
      await api.put('/users/me/password', passwordData)
      showSuccess(t('toasts.users.passwordChanged'))
    }
    catch (error: unknown) {
      showError(t('toasts.users.passwordChangeFailed'))
      throw error
    }
  }

  // Get user imports
  const fetchUserImports = async () => {
    try {
      const response = await api.get<ImportStatus[]>('/users/me/imports')
      if (response.success && response.data) {
        userImports.value = response.data
        return response.data
      }
    }
    catch (error: unknown) {
      showError(t('toasts.users.importsLoadFailed'))
      throw error
    }
  }

  // Get user stats
  const fetchUserStats = async () => {
    try {
      const response = await api.get<UserStats>('/users/me/stats')
      if (response.success && response.data) {
        userStats.value = response.data
        return response.data
      }
    }
    catch (error: unknown) {
      showError(t('toasts.users.statsLoadFailed'))
      throw error
    }
  }

  // Get user by ID
  const fetchUser = async (userId: string) => {
    try {
      const response = await api.get<User>(`/users/${userId}`)
      if (response.success && response.data) {
        return response.data
      }
    }
    catch (error: unknown) {
      showError(t('toasts.users.loadOneFailed'))
      throw error
    }
  }

  // Update user (admin only)
  const updateUser = async (userId: string, userData: UpdateUserRequest) => {
    try {
      const response = await api.put<User>(`/users/${userId}`, userData)
      if (response.success && response.data) {
        const index = users.value.findIndex(u => u.id === userId)
        if (index !== -1) {
          users.value[index] = response.data
        }
        showSuccess(t('toasts.users.updated'))
        return response.data
      }
    }
    catch (error: unknown) {
      showError(t('toasts.users.updateFailed'))
      throw error
    }
  }

  // Request a verified email change (admin only)
  const requestEmailChange = async (userId: string, data: ChangeEmailRequest) => {
    try {
      await api.post(`/users/${userId}/email-change`, data)
      showSuccess(t('toasts.users.emailChangeRequested'))
    }
    catch (error: unknown) {
      showError(t('toasts.users.emailChangeRequestFailed'))
      throw error
    }
  }

  // Confirm a pending email change from the public link. Returns the id of the account that
  // changed, which may not be the one signed in here.
  const confirmEmailChange = async (token: string) => {
    const response = await api.post<{ userId: string }>('/auth/confirm-email-change', { token })
    return response.data?.userId
  }

  // Delete user (admin only)
  const deleteUser = async (userId: string) => {
    try {
      await api.delete(`/users/${userId}`)
      users.value = users.value.filter(u => u.id !== userId)
      showSuccess(t('toasts.users.deleted'))
    }
    catch (error: unknown) {
      showError(t('toasts.users.deleteFailed'))
      throw error
    }
  }

  // Change user role (admin only)
  const changeUserRole = async (userId: string, globalRoleId: number) => {
    try {
      const response = await api.put<User>(`/users/${userId}`, { globalRole: globalRoleId })
      if (response.success && response.data) {
        const index = users.value.findIndex(u => u.id === userId)
        if (index !== -1) {
          users.value[index] = response.data
        }
        showSuccess(t('toasts.users.roleUpdated'))
        return response.data
      }
    }
    catch (error: unknown) {
      showError(t('toasts.users.roleUpdateFailed'))
      throw error
    }
  }

  // Revoke all tokens for user (admin only)
  const revokeUserTokens = async (userGuid: string) => {
    try {
      await api.post(`/auth/${userGuid}/revoke`)
      showSuccess(t('toasts.users.tokensRevoked'))
    }
    catch (error: unknown) {
      showError(t('toasts.users.tokensRevokeFailed'))
      throw error
    }
  }

  return {
    users: readonly(users),
    currentUser: readonly(currentUser),
    userImports: readonly(userImports),
    userStats: readonly(userStats),
    isLoading: readonly(isLoading),
    fetchUsers,
    fetchCurrentUser,
    updateCurrentUser,
    changePassword,
    fetchUserImports,
    fetchUserStats,
    fetchUser,
    updateUser,
    requestEmailChange,
    confirmEmailChange,
    changeUserRole,
    deleteUser,
    revokeUserTokens,
  }
}
