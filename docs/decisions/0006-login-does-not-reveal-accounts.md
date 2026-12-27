# ADR-0006: Login does not reveal which accounts exist

## Status
Accepted (2026-12-27). Closes the login half of SEC-14, which ADR-0004 left out
of scope.

## Context
Anyone calling `POST /api/v1/auth/login` directly could find out whether an
email has an account (CWE-204, CWE-208):

- After 5 wrong passwords only a real account answered "Account temporarily
  locked". An unknown email kept answering "Invalid email or password".
- A known email took about 46 ms and an unknown one 2 ms, because an unknown
  email never reached the password hash check. One request was enough.

Forgot password has a smaller difference: about 3 ms more for a known email.

## Decision
- Unknown email, wrong password and locked account return the same `401` and
  the same body. A locked account does so even when the password is correct.
- Every login does exactly one password hash check, before the outcome is
  decided. An unknown email is checked against `UnknownUserPasswordHash`: a
  singleton made with the configured hasher options, so it costs the same as a
  real hash and is not created per request.
- The lockout itself stays (5 failures, 15 minutes), and a password reset still
  clears it. The server log says when an account gets locked and when a login is
  refused because of it.
- The login page suggests waiting or resetting the password after several
  attempts, for everyone, without mentioning a lock.

## Rationale
- **Why not say "locked" when the password is correct.** That would confirm a
  guessed password during the lockout, which is what the lockout prevents.
- **Why the reset is enough for a locked-out person.** It proves control of the
  mailbox and works at once, so they do not need to be told about the lock.

## Accepted risks
- **Forgot-password timing, about 3 to 5 ms.** Known emails write a token and
  queue an email. The difference is small next to network noise, and the limit of
  10 requests a minute per IP leaves few samples to average it out. The limit of
  15 per 15 minutes per email helps too, but only as best effort: a body over
  16 KB, without a Content-Length, or with a JSON content type or encoding other
  than UTF-8 `application/json` is counted per IP only. Moving the work to a
  background job would add a queue and a new way to lose reset emails, which is
  not worth it for this app.
- **Failed-attempt counter, about 2 ms.** A wrong password on an account that is
  not locked saves the counter; unknown and locked do not. Measured locally with
  150 interleaved requests each: median 37.4 ms for unknown and locked, 39.7 ms for
  a wrong password. Accepted for the same reasons, and repeating it locks the
  account after 5 attempts, which removes the difference.
- **Hashes with another cost.** If the hasher options change, older hashes keep
  their old cost until the password changes, so those accounts differ in time from
  unknown emails. Rehash at login when changing the options.
- **Locking someone out on purpose.** Anyone can still lock a known account with
  5 wrong logins. The rate limits slow it down and a password reset undoes it.
- **Group admins can see whether an invited email has an account.** They are
  signed in and the invitation answers differently by design.

## Alternatives rejected
- **A fixed or random delay.** A fixed delay must exceed the slowest case and
  slows every login; random noise averages out.
- **Counting failures for unknown emails too.** It would need storage that anyone
  could fill, to hide what the shared answer already hides.
- **Removing the lockout and relying on the rate limits.** It would weaken the
  protection against guessing from many IP addresses.

## Sources
- CWE-204 (observable response discrepancy) and CWE-208 (observable timing
  discrepancy).
- OWASP Authentication Cheat Sheet, "Authentication and Error Messages".
