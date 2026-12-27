# fix: show the right message when signing in or using an email link

The security side is in [15](15-login-reveals-accounts.md).

## What
All reproduced on `main`:
1. Login shows the same text for wrong details, no connection and too many attempts.
2. "Forgot password" says the email was sent when the request failed.
3. Opening a reset or invitation link, or confirming an email change, says "invalid or expired" when offline or rate limited.
4. Confirming an email change while signed in goes straight to the login page, without the success message.
5. Accepting an invitation when an account already exists only says "Failed to create account".
6. A wrong current password shows `[PUT] "/api/v1/users/me/password": 401 Unauthorized`, and is sent twice.
7. Enter does not submit a backup code when logging in.
8. The login and backup code fields have `autocomplete="off"`, the Nuxt UI default. The effect on password managers is not tested.
9. The email change page without a token in its address shows a disabled button and no explanation.
10. After accepting an invitation while signed in to another account, people land on the dashboard of the old account. The page already warns about the other account.

## Cause
- `composables/api/base.ts` drops the response body and keeps only the status and a technical message. The pages in 1 to 3 do not look at the status.
- 4: `clearSession()` empties `user`, and the watcher in `plugins/auth.client.ts` then redirects to `/`.
- 6: the backend answers 401, which `base.ts` treats as an expired session, so it refreshes and tries again. `ChangePasswordModal.vue` then shows `err.message`.

## Scope
- Keep the response body in errors from `base.ts`. Never show `error.message`; also fix the import analysis in `groups/[id]/imports/add.vue` (found by reading the code).
- Choose texts by status: no connection, 429, other. The backend's error codes only repeat the status. Its messages are already in the app language.
- Login never says that an account is locked, because that reveals that it exists. Its general text suggests waiting or resetting the password.
- The 429 text must not promise "a minute": the limit per email lasts up to 15 minutes, although `Retry-After` says 60 seconds. `auth.tooManyAttempts` says "a minute" now.
- "Check your email" says "if this address is registered".
- Show "account already exists, log in" only from the invitation response, which needs a valid token.
- Return 400 for a wrong current password.
- Let the email change page finish before the redirect.
- 10: offer to log out and continue with the new account.
- Set `autocomplete` to `username`, `current-password` and `one-time-code`.

## Done when
- [ ] No connection and too many attempts each have their own message, with a way to try again
- [ ] A locked account looks the same as a wrong password
- [ ] "Check your email" only appears after a successful request, and does not confirm that an account exists
- [ ] "Invalid link" only appears when the backend says so
- [ ] The success message after an email change stays visible
- [ ] Accepting an invitation for an existing account tells people to log in
- [ ] A wrong current password has a clear message and is sent once
- [ ] No technical message is shown in these flows or in import analysis
- [ ] Enter submits a backup code
- [ ] The login and backup code fields have the right `autocomplete`
- [ ] The email change page explains a missing token
- [ ] After accepting an invitation, people can continue to the new account
