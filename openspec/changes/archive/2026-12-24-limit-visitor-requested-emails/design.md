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
- **In memory, not in the database.** A dictionary keyed by kind and user ID holds the time of the last email; expired entries are pruned once it holds more than 1000. `IMemoryCache` expires entries by system time, not by `TimeProvider`, so it would not follow the test clock. Alternative: a column or table — survives restarts and works with several app instances, but needs a migration and a write per request. Slotter runs as one instance; a restart only allows one extra email per account and kind, which an attacker cannot trigger. Recorded as decision 054.
- **Check and reserve atomically.** `TryReserve` locks, so two parallel requests cannot both send.
- **Emails of the three pages are sent after the response.** A suppressed send skips the SMTP round trip, so with inline sending a second registration of an address would answer faster if the address had an account before. `BackgroundEmailQueue` (bounded channel, hosted service) sends the registration confirmation, the registration attempt notice, the requested confirmation and the password reset in a new scope with the request's culture. This also removes the older timing difference between known and unknown addresses on the reset and resend pages. Alternative: padding responses to a fixed time (fragile, slows every request).
- **Suppression is logged with `ILogger`**, not as a business event: no user needs to see it.

## Risks / Trade-offs

- [Queued emails are lost on shutdown or when 10,000 are waiting] → A user requests the email again; the limiter allows it after an hour at the latest. Dropped sends are logged as warnings.
- [A legitimate user who lost a reset or resend email waits up to an hour] → The page text stays the same; one hour matches the issue's proposal.
- [Several app instances each keep their own limit] → Each instance allows one email per hour. Documented in the decision; switch to a database store if multi-instance hosting is added.
- [Restart resets the limit] → At most one extra email per account and kind per restart.
