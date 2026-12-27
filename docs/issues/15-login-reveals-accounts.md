# fix: stop login from revealing which accounts exist (rest of SEC-14)

## What
Anyone can find out whether an email has an account, by calling the API directly:
1. After 5 wrong passwords, only a real account answers "Account temporarily locked". An unknown email keeps answering "Invalid email or password".
2. A wrong login takes about 46 ms for a known email and 2 ms for an unknown one. One request is enough, and it locks nobody.
3. Forgot password is slower for known emails (about 4 ms against 1 ms). Its status, body and headers are the same.

Measured locally on `main` with the real rate limits, 120 requests per case for 2 and 3. The rate limits themselves are the same for known and unknown emails.

## Why
This is the half of SEC-14 that ADR-0004 and GitLab #50 left out of scope (CWE-204, CWE-208).

## Cause
1. `LoginAsync` in `AuthenticationService.cs` returns `AccountLocked` before it checks the password. Unknown emails have no lockout.
2. It returns before the password hash check when the user does not exist. The locked answer skips the check too.
3. `InitiatePasswordResetAsync` in `PasswordResetService.cs` only writes a token and an email for known users.

## Scope
- Give a locked account the same status and body as a wrong password. Log the real reason on the server.
- Do one password hash check on every login: unknown (dummy hash), locked and normal.
- Do not show "locked" only when the password is correct: that confirms a guessed password.
- Keep the lockout itself, and keep password reset clearing it: that is how a locked-out person gets back in.
- Update `LockoutTests`, which expects the "locked" message, and record the decision in an ADR.
- Forgot password timing: move the account lookup to a background job, or accept the risk in the ADR.
- Not doing: anyone can still lock an account on purpose with 5 wrong logins, and group admins can see whether an invited email has an account.

## Done when
- [ ] Unknown, wrong password and locked return the same status and body, also with the correct password while locked
- [ ] All three do one password hash check, and measured times are close
- [ ] A password reset still unlocks the account
- [ ] The log still shows that an account was locked
- [ ] Forgot password timing is fixed or accepted in the ADR
