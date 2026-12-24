## Context

`Register.razor` handles a used address in `ReportUsedEmailAsync`: it hashes the password (to match the response time of the new-account path), sends `IAccountEmailSender.SendRegistrationAttemptAsync` and redirects to the confirmation page. The owner is found by email or user name, so one account can be reached through two addresses.

## Goals / Non-Goals

**Goals:**
- At most one registration attempt email per account and hour.
- Same response page whether or not an email is sent.

**Non-Goals:**
- Per-client rate limiting of `/account/register`. The client address depends on the reverse proxy and forwarded headers setup of each instance; this needs its own change if wanted.
- Limits for password reset and resend confirmation emails. They have the same flooding risk; a separate issue can cover them with the same limiter.

## Decisions

- **Limit per account, not per address.** The key is the owner's user ID. An owner matched by user name and by email shares one limit, so two spellings cannot double the emails.
- **Window starts at the last sent email.** The limiter records the time of the email that was sent; attempts until one hour later send nothing. The time comes from `TimeProvider`, so tests use the fixed clock. The attempt is recorded before sending, also if the send fails, so a broken SMTP server is not retried on every request.
- **In memory (`IMemoryCache`), not in the database.** An entry per account with absolute expiry one hour after the email. Alternatives: a column on `ApplicationUser` or a table — survives restarts and works with several app instances, but needs a migration and a write per attempt. Slotter runs as one instance; a restart only allows one extra email per account, which an attacker cannot trigger. Recorded as a decision in `docs/development/decisions.md`.
- **Check and record atomically.** `TryReserve(userId)` uses a lock (or `GetOrCreate` with a lock) so two parallel requests cannot both send.
- **Suppression is logged with `ILogger`**, not as a business event: no user needs to see it.

## Risks / Trade-offs

- [Response time differs when no email is sent] → An attacker can only observe a suppressed send for an address that had an attempt within the last hour, which already implies the address is in use. Sending stays synchronous as before; the existing password hash keeps the CPU part equal. Accepted.
- [Several app instances each keep their own limit] → Each instance allows one email per hour. Documented in the decision; switch to a database store if multi-instance hosting is added.
- [Restart resets the limit] → At most one extra email per account per restart.
