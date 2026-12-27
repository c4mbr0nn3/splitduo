<script setup lang="ts">
import { en, it } from '@nuxt/ui/locale'

const { locale } = useI18n()
const uiLocales: Record<string, typeof en> = { en, it }
const uiLocale = computed(() => uiLocales[locale.value] ?? en)

// The browser bar matches the page. Both of nuxt.config's per-system-scheme tags
// get the same value, because the theme saved in the app outranks the system one.
const colorMode = useColorMode()
const browserBarColor = computed(() => colorMode.value === 'dark' ? '#08201d' : '#f2f8f6')
useHead({
  // Screen readers pick their voice, and browsers their hyphenation, from this
  htmlAttrs: {
    lang: () => uiLocale.value.code,
    dir: () => uiLocale.value.dir,
  },
  meta: [
    { key: 'theme-color-light', name: 'theme-color', content: browserBarColor, media: '(prefers-color-scheme: light)' },
    { key: 'theme-color-dark', name: 'theme-color', content: browserBarColor, media: '(prefers-color-scheme: dark)' },
  ],
})

// Web Push: bootstrap once per authenticated period — app mount covers a
// restored session and the auth watcher (inside usePushSession) covers a
// login completed without a reload; logout resets the gate. Skipped for
// anonymous visitors — the push endpoints require auth and would 401 on
// every public pageview.
const push = usePush()
const { isAuthenticated } = useAuth()
const pushSession = usePushSession(push, isAuthenticated)

onMounted(() => {
  pushSession.ensure()

  // Guarded: browsers and webviews without service-worker support (or a non-secure
  // origin) leave `navigator.serviceWorker` undefined, and an unguarded access would
  // throw out of this hook on every page load.
  if ('serviceWorker' in navigator) {
    navigator.serviceWorker.addEventListener('message', (event: MessageEvent) => {
      const data = event.data as { type?: string, url?: string } | undefined
      if (data?.type === 'NAVIGATE' && typeof data.url === 'string') {
        void navigateTo(data.url)
      }
    })
  }
})
</script>

<template>
  <UApp :locale="uiLocale">
    <NuxtLoadingIndicator
      color="var(--ui-primary)"
      :height="3"
      :throttle="100"
      :duration="1500"
      error-color="var(--ui-error)"
    />
    <NuxtLayout>
      <NuxtPage />
    </NuxtLayout>
    <PwaUpdate />
    <PwaInstall />
    <PwaOffline />
  </UApp>
</template>
