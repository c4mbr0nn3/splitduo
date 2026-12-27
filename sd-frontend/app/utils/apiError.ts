/**
 * What `useApi` throws. `message` is technical (method, URL, status): never show it.
 * Use `useFailureMessage` for the words people see.
 */
export type RequestError = Error & {
  /** 500 when no answer arrived, so callers always have a number; check `noConnection` first. */
  statusCode: number
  /** The response body; empty for some errors, such as the rate limiter's 429. */
  data?: unknown
  noConnection: boolean
}

export function toApiError(error: unknown): RequestError {
  const failed = error as { status?: number, message?: string, data?: unknown }
  const apiError = createError({
    statusCode: failed.status || 500,
    statusMessage: failed.message || 'API Error',
    data: failed.data,
  })
  return Object.assign(apiError, { noConnection: !failed.status }) as RequestError
}

/**
 * - `noConnection`: no answer arrived
 * - `tooManyAttempts`: the rate limiter stopped the request
 * - `refused`: the backend looked at the request and said no; only the caller knows what that means
 * - `unexpected`: anything else, such as a server error
 */
export type ApiFailure = 'noConnection' | 'tooManyAttempts' | 'refused' | 'unexpected'

export function apiFailure(error: unknown): ApiFailure {
  const { noConnection, statusCode } = (error ?? {}) as Partial<RequestError>
  if (noConnection) return 'noConnection'
  if (statusCode === 429) return 'tooManyAttempts'
  if (statusCode === 400 || statusCode === 401) return 'refused'
  return 'unexpected'
}

/** The backend's own explanation, already in the app language; undefined when it gave none. */
export function backendMessage(error: unknown): string | undefined {
  const { data } = (error ?? {}) as { data?: { error?: { message?: unknown } } | null }
  const message = data?.error?.message
  return typeof message === 'string' && message ? message : undefined
}
