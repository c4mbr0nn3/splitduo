<template>
  <UHeader
    title="SplitDuo"
    to="/dashboard"
    mode="drawer"
  >
    <template #title>
      <!-- With enlarged text the name may not fit. It then wraps out of sight whole, never cut in half -->
      <div class="flex h-7 min-w-0 flex-wrap items-center gap-x-2 overflow-hidden">
        <!-- The name is written next to it, so the mark needs no text of its own -->
        <img
          src="/logo.svg"
          class="size-7 shrink-0"
          alt=""
        >
        <span class="font-display text-xl/7 font-semibold">SplitDuo</span>
      </div>
    </template>
    <UNavigationMenu
      :items="navigationItems"
    />
    <template #right>
      <div class="flex items-center gap-2">
        <UColorModeButton
          variant="ghost"
          color="neutral"
        />
        <LayoutLogoutButton class="hidden md:inline-flex" />
      </div>
    </template>

    <template #body>
      <div class="flex flex-1 flex-col">
        <div class="flex items-center gap-3">
          <UserAvatar
            v-if="user"
            :user="user"
            size="xl"
          />
          <div class="min-w-0">
            <p class="font-semibold text-highlighted truncate">
              {{ user?.firstName || $t('layout.userFallback') }} {{ user?.lastName || '' }}
            </p>
            <p class="text-sm text-muted truncate">
              {{ user?.email || '' }}
            </p>
          </div>
        </div>
        <UNavigationMenu
          class="mt-6"
          orientation="vertical"
          :items="navigationItems"
          :ui="{ list: 'space-y-1', link: 'px-4 py-3 text-base' }"
        />
        <div class="mt-auto pt-8">
          <LayoutLogoutButton class="-ms-4" />
        </div>
      </div>
    </template>
  </UHeader>
</template>

<script setup lang="ts">
import type { BadgeProps } from '@nuxt/ui'

const { t } = useI18n()
const { user, isGlobalAdmin } = useAuth()
const { settings, update: updateUserSettings } = useUserSettings()
const { notifications } = useSystemNotifications()
const colorMode = useColorMode()

const updateNotification = computed(() =>
  notifications.value.find(n => n.type === 'update-available'),
)

const route = useRoute()

// Persist color-mode toggles from UColorModeButton to the backend.
// Skip when the change originates from syncFromUser (server → client apply),
// detected by matching the last-known-good server theme.
watch(() => colorMode.preference, (preference) => {
  const theme = preference === 'system' ? 'auto' : preference
  if (theme === settings.value.theme) return
  updateUserSettings({ theme })
})

const navigationItems = computed(() => {
  const items = [
    {
      to: '/dashboard',
      label: t('nav.dashboard'),
      icon: 'i-lucide-home',
      active: route.path.startsWith('/dashboard'),
    },
    {
      to: '/groups',
      label: t('nav.groups'),
      icon: 'i-lucide-users',
      active: route.path.startsWith('/groups'),
    },
    {
      to: '/profile',
      label: t('nav.profile'),
      icon: 'i-lucide-heart',
      active: route.path.startsWith('/profile'),
    },
  ]

  // Add admin menu for admin users
  if (isGlobalAdmin.value) {
    items.push({
      to: '/admin',
      label: t('nav.admin'),
      icon: 'i-lucide-shield-user',
      active: route.path.startsWith('/admin'),
      ...(updateNotification.value
        ? {
            badge: {
              label: '1',
              color: 'primary',
              variant: 'solid',
              size: 'sm',
            } satisfies BadgeProps,
          }
        : {}),
    })
  }

  return items
})
</script>
