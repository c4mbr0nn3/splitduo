# fix: tell people what went wrong when signing in or using an email link

## What
1. Messages from the backend never reach the user, for example that an account is locked or already exists.
2. "Forgot password" says the email was sent even when the request failed, for example without a connection or after too many attempts.
3. Password reset, invitation and email change pages call every failure an invalid or expired link, also when the connection failed.
4. Confirming an email change while signed in goes straight to the login page, without the success message (reproduced with a simulated answer).
5. After accepting an invitation while signed in with another account, people land on the dashboard of the old account.
6. The login fields and the backup code field do not set `autocomplete`, so Nuxt UI uses "off". That can get in the way of password managers.
7. Enter does not submit a backup code.
8. The email change page without a token in its address shows a disabled button and no explanation.

9. When changing the password fails, the dialog shows a technical message such as `[PUT] "/api/v1/users/me/password": 400` (reproduced with a simulated answer).

Apart from 4 and 9, these were found by reading the code.

## Cause
1. `composables/api/base.ts` replaces every error with a new one that has only the status and a technical message. The response body is lost, so checks such as `error.data?.error?.message` in `reset-password.vue` never find anything.
2. The `catch` in `forgot-password.vue` shows success for every error. The backend already answers with success for unknown addresses, so this is not needed to keep them secret.
3. The pages do not look at the status code.
4. `clearSession()` empties `user`, and the watcher in `plugins/auth.client.ts` then redirects to `/`.
9. `ChangePasswordModal.vue` shows `err.message`, which is that technical message.

## Scope
- Keep the response body, or at least the error code and message, in the error from `base.ts`. Check every caller that shows `error.message`.
- Show translated texts by error code where possible, because backend messages may not be in the app language.
- Show an error with a way to try again for connection problems and 429, and "invalid link" only when the backend says so.
- Never reveal whether an email address has an account.
- Use `changePassword.failedMessage` in the password dialog when there is no translated reason.
- Let the email change page finish before the redirect.
- Set `autocomplete` to `username`, `current-password` and `one-time-code`.

## Done when
- [ ] A locked account, too many attempts and no connection each have their own message
- [ ] "Check your email" only appears when the request succeeded
- [ ] The success message after an email change stays visible
- [ ] No technical message is ever shown to people
- [ ] A password manager can fill in the login form
- [ ] Unknown email addresses still get the same answer as known ones
