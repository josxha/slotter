## 1. Limiter

- [x] 1.1 Add `AnonymousEmailLimiter` (singleton, in-memory dictionary + `TimeProvider`, kinds `RegistrationAttempt`, `ConfirmationResend`, `PasswordReset`, one-hour window per kind and user ID, thread-safe `TryReserve`) and register it in `Program.cs`. Verify with `AnonymousEmailLimiterTests`: first call true, second within 59 min false, after 60 min true, other user and other kind independent, parallel calls reserve once.

## 2. Pages

- [x] 2.1 `Register.razor` `ReportUsedEmailAsync`: send the attempt email only if `TryReserve(RegistrationAttempt, owner.Id)`; keep hashing and redirect; the new-account confirmation email stays unlimited. Verify with the register page tests: second attempt within the hour sends nothing and shows the confirmation page; owner matched by user name and by email share the limit.
- [x] 2.2 `ResendEmailConfirmation.razor`: send only if `TryReserve(ConfirmationResend, user.Id)`; same message either way. Verify with its page tests: second request within the hour sends nothing; a request right after registration sends.
- [x] 2.3 `ForgotPassword.razor`: send only if `TryReserve(PasswordReset, user.Id)`; same redirect either way. Verify with its page tests: second request within the hour sends nothing, a request 60 minutes later sends.
- [x] 2.4 Send the emails of the three pages through `BackgroundEmailQueue` (bounded channel, hosted service, request culture, new scope) so the response time does not depend on whether an email is sent; acceptance tests read `Emails.Sent` after the queue is idle. Verify with `BackgroundEmailQueueTests` and the account-emails and local-accounts scenarios.
- [x] 2.5 Log suppressed sends with `ILogger` (kind, user ID). Verify by code review.

## 3. Acceptance tests

- [x] 3.1 Bind the new account-emails steps (`… N minutes ago` by acting at the clock moved back with `SlotterServer.AtAsync`, `requests a new confirmation email`, `gets no email`, `no email is sent and the page shows the same confirmation message` for resend) and list the six new scenarios in `covered-scenarios.txt`. Verify by running the account-emails scenarios and "Register with a used email" locally.

## 4. Documentation

- [x] 4.1 Add a decision to `docs/development/decisions.md` (in-memory limit per account and kind, alternatives). Mention the limit in `docs/get-started/email.md` where account emails are described; check `docs/get-started/privacy.md` (only user IDs and times in memory, no new stored data). Verify with the strict docs build in CI.

## Workflow follow-up

- Draft PR, AI review, Joscha tries the PR and confirms, then `/openspec-archive-change` and ready.
