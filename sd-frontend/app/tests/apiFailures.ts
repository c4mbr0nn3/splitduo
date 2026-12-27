import { toApiError } from '~/utils/apiError'

// The errors `useApi` throws, built by the code it uses itself, for tests that mock it.
// Their technical messages are realistic on purpose: a page that shows one fails its test.

export const noConnection = () => toApiError(new TypeError('[POST] "/api/v1/x": <no response> Failed to fetch'))

/** The rate limiter answers without a body. */
export const tooManyAttempts = () => toApiError({ status: 429, message: '[POST] "/api/v1/x": 429 Too Many Requests' })

export const serverError = () => toApiError({ status: 500, message: '[POST] "/api/v1/x": 500 Internal Server Error' })

export const refused = (message: string, status = 400) => toApiError({
  status,
  message: `[POST] "/api/v1/x": ${status}`,
  data: { success: false, error: { code: 'ERROR', message } },
})

/** Request validation answers with field errors and without a message of its own. */
export const invalidInput = () => toApiError({
  status: 400,
  message: '[POST] "/api/v1/x": 400 Bad Request',
  data: { title: 'One or more validation errors occurred.', errors: { FirstName: ['Not allowed.'] } },
})

/** Matches the technical part of the messages above. */
export const technical = /\[(?:GET|POST|PUT)\]|\/api\/v1|Failed to fetch/
