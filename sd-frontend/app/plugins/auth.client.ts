export default defineNuxtPlugin({
  name: 'auth-init',
  async setup() {
    const { initialize, user } = useAuth()
    const { syncFromUser } = useUserSettings()

    // Initialize auth state when the app starts
    await initialize()

    // Apply saved theme whenever user state changes (login, refresh, reload)
    watch(user, (u) => {
      if (u) syncFromUser(u)
    }, { immediate: true })

    // Redirect to / when user becomes null mid-session (e.g. failed token refresh).
    // Pages with the 'auth' layout work signed out: leaving them would hide the result of
    // an email link, or the form behind it, before people can read it.
    watch(user, (val) => {
      if (!val && useRoute().meta.layout !== 'auth') {
        navigateTo('/')
      }
    })
  },
})
