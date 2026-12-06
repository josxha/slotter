## 1. Data and activity

- [ ] 1.1 `CreatedAt`, `LastActivityAt` on accounts, nullable `EventRegistration.UserId`, migration `AddDataCleanup` (D2) (verified by every database test, which applies all migrations)
- [ ] 1.2 Activity on sign-in and once a day per request (D3) (verified by `AccountActivityTests`)
- [ ] 1.3 User list shows last activity (verified manually with Playwright)

## 2. Anonymization on account deletion

- [ ] 2.1 `BookingAnonymizer`, used by `BookingDeletionParticipant` for "keep" (verified by `BookingDeletionTests` / updated keep test)
- [ ] 2.2 Registrations: delete upcoming, anonymize or delete past (verified by `EventRegistrationServiceTests.Deleting_the_participant_account_*`)
- [ ] 2.3 `EventLogDeletionParticipant` and "deleted user" display in the event log (verified by `EventLogTests`)
- [ ] 2.4 Delete dialog wording (verified by `ResourceTests`)

## 3. Cleanup

- [ ] 3.1 `DataCleanupRules`: cutoff validation and conversion (verified by `DataCleanupRulesTests`)
- [ ] 3.2 `DataCleanupService` preview and run for all sections and modes, permission, transaction, event log entry (verified by `DataCleanupServiceTests`)
- [ ] 3.3 Permission `CleanUpData` with resx (verified by `ResourceTests`, `PermissionTests`)

## 4. UI

- [ ] 4.1 `/data-cleanup` page, dialog, nav entry, resx en/de (verified manually with Playwright, en and de)

## 5. Docs

- [ ] 5.1 `docs/features/data-cleanup.md`, `users.md` (deletion, last activity), `event-log.md`, `docs/features/index.md`, `docs/index.md` card, README feature list, screenshot (verified by `zensical build --strict` in CI)
- [ ] 5.2 Decision log entry 034 (anonymize instead of delete)
