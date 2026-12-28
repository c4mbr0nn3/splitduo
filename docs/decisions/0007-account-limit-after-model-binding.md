# ADR-0007: Count the limit per account after model binding

## Status
Accepted (2026-12-28). Replaces the per-account half of ADR-0002: how the email is
found and where the limit runs. The limits themselves stay.

## Context
ADR-0002 limits auth requests per account email, 15 per 15 minutes. A middleware
read the email from the body before model binding read it again. Whenever the two
readers understood a request differently, it was not counted: `text/json`,
`application/*+json`, UTF-16, a body over 16 KB or one without a `Content-Length`.
Someone with many IP addresses could skip the limit that exists to stop them
(CWE-436, interpretation conflict).

## Decision
- `AccountRateLimitFilter`, an action filter, counts the email that the action
  receives. Request bodies name it through `IAccountRequest`.
- It covers login, forgot password, reset password and the reset link check. They
  share one counter per account.
- The middleware that read the body is gone, and so is the `GlobalLimiter`.
- A rejected request gets the same answer as before: 429, `Retry-After: 60`, no
  body.

## Rationale
- **Why not accept only `application/json`.** Refusing other formats is good
  advice for an API in general, but two readers would remain, and the next
  difference between them would open the gap again.
- **The limit per IP now runs first.** Each new address costs memory, and the limit
  per IP bounds how many of them one client can send. Requests it rejects no longer
  use up the account's limit.

## Consequences
- A new endpoint that takes an account email needs the filter, and `IAccountRequest`
  on its body. Nothing adds them by itself.
- Requests that fail validation are not counted per account. They never reach the
  password check or send an email, and they still count per IP.
- The counters are still in memory, per app instance (see ADR-0002).

## Sources
- CWE-436 (interpretation conflict).
- OWASP Authentication Cheat Sheet (count failed logins per account, not per IP) and
  REST Security Cheat Sheet (415 and 413).
- ASP.NET Core docs: filters (action filters read the bound arguments and can stop
  the request) and rate limiting (limits keyed on user input can use up memory).
