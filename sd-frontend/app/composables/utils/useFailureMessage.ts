import type { ApiFailure } from '~/utils/apiError'

export default function useFailureMessage() {
  const { t } = useI18n()

  /**
   * Says what went wrong with a request and what to do next. `refused` is the text for a
   * request the backend turned down, because its meaning depends on what was asked.
   */
  const failureMessage = (error: unknown, refused: string): string => {
    const messages: Record<ApiFailure, string> = {
      noConnection: t('failures.noConnection'),
      tooManyAttempts: t('failures.tooManyAttempts'),
      unexpected: t('failures.unexpected'),
      refused,
    }
    return messages[apiFailure(error)]
  }

  return { failureMessage }
}
