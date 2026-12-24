## Context

Three anonymous pages send account emails:
- `Register.razor` `ReportUsedEmailAsync`: registration attempt notice to the owner of a used address (owner found by email or user name), after hashing the password to match the response time of the new-account path.
- `ResendEmailConfirmation.razor`: confirmation link to any account found by email.
- `ForgotPassword.razor`: reset link to confirmed local accounts.

## Goals / Non-Goals

**Goals:**
- At most one email per account, kind and hour for these three paths.
- Same response page whether or not an email is sent.

**Non-Goals:**
- Per-client rate limiting of the account pages. The client address depends on the reverse proxy and forwarded headers setup of each instance; this needs its own change if wanted.
- Limits for emails triggered by signed-in users (email change) or administrators (invitation): they are not open to anonymous abuse.

## Decisions

- **One limiter, keyed by kind and user ID.** `AnonymousEmailLimiter.TryReserve(kind, userId)` with kinds `RegistrationAttempt`, `ConfirmationResend`, `PasswordReset`. Keyed by account, not address: an owner matched by user name and by email shares one limit.
- **Kinds are separate.** A blocked password reset must not block the registration notice or a confirmation resend, and the other way round; one shared limit would let an attacker suppress a legitimate reset mail by triggering a cheap other kind.
- **The registration confirmation email does not count.** A user whose first mail went to spam can request a new one at once. The registration path cannot be repeated for the same account, so this adds no flooding path.
- **Window starts at the last sent email.** The time comes from `TimeProvider`, so tests use the fixed clock. The slot is reserved before sending, also if the send fails, so a broken SMTP server is not retried on every request.
- **In memory (`IMemoryCache`), not in the database.** One entry per kind and account with absolute expiry one hour after the email. Alternative: a column or table — survives restarts and works with several app instances, but needs a migration and a write per request. Slotter runs as one instance; a restart only allows one extra email per account and kind, which an attacker cannot trigger. Recorded as a decision in `docs/development/decisions.md`.
- **Check and reserve atomically.** `TryReserve` locks, so two parallel requests cannot both send.
- **Suppression is logged with `ILogger`**, not as a business event: no user needs to see it.

## Risks / Trade-offs

- [Response time differs when no email is sent] → A suppressed send only happens for an account that got an email of that kind within the hour, so the address is known to be in use only to someone who could already probe it with the first request. The existing password hash keeps the CPU part of registration equal. Accepted.
- [A legitimate user who lost a reset or resend email waits up to an hour] → The page text stays the same; one hour matches the issue's proposal.
- [Several app instances each keep their own limit] → Each instance allows one email per hour. Documented in the decision; switch to a database store if multi-instance hosting is added.
- [Restart resets the limit] → At most one extra email per account and kind per restart.
