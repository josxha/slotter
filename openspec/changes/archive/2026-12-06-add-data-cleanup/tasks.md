## 1. Data and activity

- [x] 1.1 `CreatedAt`, `LastActivityAt` on accounts, nullable `EventRegistration.UserId`, migration `AddDataCleanup` (D2) (verified by every database test, which applies all migrations)
- [x] 1.2 Activity on sign-in and once a day per request (D3) (verified by `AccountActivityTests`)
- [x] 1.3 User list shows last activity (verified manually with Playwright)

## 2. Anonymization on account deletion

- [x] 2.1 `BookingAnonymizer`, used by `BookingDeletionParticipant` for "keep" (verified by `BookingServiceTests.Bookings_of_deleted_accounts`)
- [x] 2.2 Registrations: delete upcoming, anonymize or delete past (verified by `EventRegistrationServiceTests.Deleting_the_participant_account_deletes_the_registration`, `Deleting_the_participant_account_after_the_start_keeps_or_deletes_the_registration`)
- [x] 2.3 `EventLogDeletionParticipant` and "deleted user" display in the event log (verified by `AccountActivityTests.Deleting_an_account_removes_its_name_from_the_event_log`, `EventLogTests.Account_creation_and_deletion_are_recorded`)
- [x] 2.4 Delete dialog wording (verified by `ResourceTests`)

## 3. Cleanup

- [x] 3.1 `DataCleanupRules`: cutoff validation and conversion (verified by `DataCleanupRulesTests`)
- [x] 3.2 `DataCleanupService` preview and run for all sections and modes, permission, transaction, event log entry (verified by `DataCleanupServiceTests`)
- [x] 3.3 Permission `CleanUpData` with resx (verified by `ResourceTests`, `RoleRulesTests`)

## 4. UI

- [x] 4.1 `/data-cleanup` page, dialog, nav entry, resx en/de (verified manually with Playwright, en and de)

## 5. Docs

- [x] 5.1 `docs/features/data-cleanup.md`, `users.md` (deletion, last activity), `event-log.md`, `docs/features/index.md`, `docs/index.md` card, README feature list, screenshot (verified by `zensical build --strict` in CI)
- [x] 5.2 Decision log entry 034 (anonymize instead of delete)

## 6. Review follow-up

- [x] 6.1 Accounts section requires "Manage users" and skips accounts the actor may not manage; event log section requires "View event log"; page shows permitted sections only
- [x] 6.2 Accounts cutoff at least 30 days back; first valid local time when midnight is skipped
- [x] 6.3 Upcoming bookings of deleted accounts are deleted in both modes
- [x] 6.4 "Events → anonymize" also anonymizes event bookings
- [x] 6.5 Event log: `UserId` detail, case-insensitive name match, responsible changes without names; event history stores responsible user ids
- [x] 6.6 Self-service account deletion runs the deletion participants
- [x] 6.7 Nits: `RunAsSystemAsync` internal, sign-in activity failure logged, system run template without actor, debounce token disposed
