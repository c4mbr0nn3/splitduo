// https://nuxt.com/docs/api/configuration/nuxt-config
export default defineNuxtConfig({
  modules: ['@vite-pwa/nuxt', '@nuxt/ui', '@nuxt/eslint', '@nuxtjs/i18n'],

  ssr: false,

  devtools: { enabled: true },

  app: {
    // @ts-expect-error spaLoadingTemplate is a valid Nuxt 4 app option but missing from @nuxt/schema types
    spaLoadingTemplate: true,
    head: {
      // Before app.vue sets the active language, and on Nuxt's own error page, which
      // replaces app.vue and is always in English
      htmlAttrs: { lang: 'en' },
      title: 'SplitDuo',
      titleTemplate: '%s | SplitDuo',
      link: [
        { rel: 'manifest', href: '/manifest.webmanifest' },
        { rel: 'apple-touch-icon', href: '/apple-touch-icon-180x180.png' },
      ],
      meta: [
        // Until app.vue takes over with the user's saved theme, follow the system
        { key: 'theme-color-light', name: 'theme-color', content: '#f2f8f6', media: '(prefers-color-scheme: light)' },
        { key: 'theme-color-dark', name: 'theme-color', content: '#08201d', media: '(prefers-color-scheme: dark)' },
        { name: 'apple-mobile-web-app-capable', content: 'yes' },
        { name: 'mobile-web-app-capable', content: 'yes' },
        { name: 'apple-mobile-web-app-status-bar-style', content: 'default' },
        { name: 'apple-mobile-web-app-title', content: 'SplitDuo' },
      ],
    },
  },

  css: [
    '@fontsource-variable/geist',
    '@fontsource-variable/gabarito',
    '~/assets/css/main.css',
  ],

  colorMode: {
    storage: 'cookie',
    // @ts-expect-error cookieKey is a valid @nuxtjs/color-mode option but missing from its types
    cookieKey: 'nuxt-color-mode',
  },

  // Fonts ship with the app, so nothing is requested from a third party
  ui: {
    fonts: false,
  },

  runtimeConfig: {
    public: {
      apiBaseUrl: '/api/v1',
      appVersion: process.env.NUXT_PUBLIC_APP_VERSION || 'dev',
    },
  },

  compatibilityDate: '2025-07-16',

  typescript: {
    typeCheck: false,
  },

  hooks: {
    'prerender:routes'({ routes }) {
      routes.clear() // Do not generate any routes (except the defaults)
    },
    'modules:done': async () => {
      const { checkLocaleParity } = await import(new URL('./scripts/check-locale-parity.mjs', import.meta.url).href)
      const result = checkLocaleParity()
      if (!result.ok) {
        const lines = result.errors.flatMap((e: { file: string, missing: string[], extra: string[], error?: string }) => {
          const out = [`\n  ${e.file}:`]
          if (e.missing.length) out.push(`    Missing keys: ${e.missing.join(', ')}`)
          if (e.extra.length) out.push(`    Extra keys:   ${e.extra.join(', ')}`)
          if (e.error) out.push(`    Error: ${e.error}`)
          return out
        })
        throw new Error(`Locale key parity check failed:${lines.join('\n')}`)
      }
    },
  },

  eslint: {
    config: {
      stylistic: true,
    },
  },

  i18n: {
    strategy: 'no_prefix',
    defaultLocale: 'en',
    // @ts-expect-error lazy is a valid @nuxtjs/i18n v10 option but missing from its types
    lazy: true,
    langDir: 'locales',
    locales: [
      { code: 'en', file: 'en.json', name: 'English' },
      { code: 'it', file: 'it.json', name: 'Italiano' },
    ],
    detectBrowserLanguage: {
      useCookie: true,
      cookieKey: 'i18n_redirected',
      redirectOn: 'root',
    },
    experimental: {
      typedOptionsAndMessages: 'default',
    },
  },

  pwa: {
    registerType: 'prompt',
    strategies: 'buildSW',
    // Installed clients update by re-fetching this exact URL, so the name must not change.
    filename: 'sw.js',
    buildSW: {
      swSrc: 'app/service-worker/sw.ts',
      // The module scans .output/public and adds the web manifest and Nuxt's
      // build metadata JSON itself; this pattern adds the hashed client assets.
      // NOTE: the SPA shell (/index.html) is deliberately NOT precached —
      // it is served via a NetworkFirst 'app-shell' runtime cache in sw.ts
      // (a null-revision precache entry would pin a stale shell forever).
      globPatterns: ['_nuxt/**/*.{js,css}', '_nuxt/**/*-latin-wght-normal*.woff2'],
    },
    devOptions: {
      enabled: true,
      suppressWarnings: true,
      type: 'module',
    },
    manifest: {
      id: '/',
      name: 'SplitDuo',
      short_name: 'SplitDuo',
      description: 'Expense splitting app for small groups — couples, housemates, travel companions, or anyone sharing costs.',
      lang: 'en',
      dir: 'ltr',
      categories: ['finance', 'productivity'],
      theme_color: '#08201d',
      background_color: '#08201d',
      display: 'standalone',
      display_override: ['standalone', 'minimal-ui'],
      icons: [
        {
          src: 'pwa-64x64.png',
          sizes: '64x64',
          type: 'image/png',
        },
        {
          src: 'pwa-192x192.png',
          sizes: '192x192',
          type: 'image/png',
        },
        {
          src: 'pwa-512x512.png',
          sizes: '512x512',
          type: 'image/png',
        },
        {
          src: 'maskable-icon-512x512.png',
          sizes: '512x512',
          type: 'image/png',
          purpose: 'maskable',
        },
      ],
    },
  },
})
