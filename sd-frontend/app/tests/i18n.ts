import { createI18n } from 'vue-i18n'

import en from '~~/i18n/locales/en.json'
import it from '~~/i18n/locales/it.json'

// The real locale files, for tests where the translated text is the behaviour.
// Mock 'vue-i18n' partially so that `useI18n` returns `i18n.global`.
export const i18n = createI18n({
  legacy: false,
  locale: 'it',
  fallbackLocale: 'en',
  messages: { en, it },
  missingWarn: false,
  fallbackWarn: false,
})
