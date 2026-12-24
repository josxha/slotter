## 1. Limiter

- [ ] 1.1 Add `RegistrationAttemptLimiter` (singleton, `IMemoryCache` + `TimeProvider`, one-hour window per user ID, thread-safe `TryReserve`) and register it in `Program.cs`. Verify with `RegistrationAttemptLimiterTests`: first call true, second within 59 min false, after 60 min true, different users independent, parallel calls reserve once.

## 2. Registration

- [ ] 2.1 In `Register.razor` `ReportUsedEmailAsync`, send the attempt email only if `TryReserve(owner.Id)` succeeds; log suppressed attempts with `ILogger`; keep hashing and redirect unchanged. Verify with the register page tests (`RegisterTests` or the existing used-email test class): second attempt within the hour sends no email and shows the confirmation page; owner matched by user name and by email share the limit.

## 3. Acceptance tests

- [ ] 3.1 Bind `a visitor registered "…" N minutes ago` (register at the clock moved back with `SlotterServer.AtAsync`) and `no account is created, the confirmation page is shown and "…" gets no email`; list "Repeated registration with a used email" and "Registration with a used email an hour later" in `covered-scenarios.txt`. Verify by running the three local-accounts registration scenarios locally.

## 4. Documentation

- [ ] 4.1 Add a decision to `docs/development/decisions.md` (in-memory limit per account, alternatives). Check `docs/get-started/email.md` and `docs/get-started/privacy.md`: mention the limit where registration attempt emails are described; the limiter keeps only user IDs and times in memory, note in the data inventory if it lists in-memory data. Verify with the strict docs build in CI.

## Workflow follow-up

- Draft PR, AI review, Joscha tries the PR and confirms, then `/openspec-archive-change` and ready.
