## 1. Domain and data

- [x] 1.1 Add `EventMinimum` (lead unit enum, deadline from start and lead, checks) and verify with `EventMinimumTests`
- [x] 1.2 Add minimum, lead, `MinimumCheckedAt` and `CancelledAutomatically` to `Event`, minimum and lead to `EventTemplate`, `EventChangeKind.AutoCancelled`; add migration `AddEventMinimumParticipants`; verify `dotnet test Slotter.Tests` passes in full
- [x] 1.3 Add the new columns to backups and verify with the backup tests

## 2. Saving events and templates

- [x] 2.1 Validate minimum and deadline in `EventMinimum`/`EventService` (range, < places, registration on, deadline in the past when changed, clear marker on change), record changes as "registration settings" in the history; verify with `EventServiceTests`
- [x] 2.2 Carry minimum and deadline in `EventTemplateService` (save, create event from template) and verify with `EventTemplateServiceTests`

## 3. Automatic cancellation

- [x] 3.1 Extract `CancelInTransactionAsync` and `NotifyCancelledAsync` from `CancelAsync` and add `CancelBelowMinimumAsync`; verify existing cancel tests still pass
- [x] 3.2 Run the minimum check every minute before the waiting-list processing, set `MinimumCheckedAt` when reached; verify with tests for too few, enough, cancellation after the deadline and started events
- [x] 3.3 Localized reason in registration, waiting-list and responsible-user emails, event log type `EventCancelledAutomatically` (resx en/de); verify with email and event log tests

## 4. UI

- [x] 4.1 Event form: minimum, deadline amount and unit in the registration settings (resx en/de); verify with bUnit tests of the event form and templates form
- [x] 4.2 Event page: minimum note until the deadline, "cancelled: Minimum number of participants not reached"; history shows "automatic"; verify with bUnit tests

## 5. Acceptance tests and docs

- [x] 5.1 Bind the steps of the new and changed scenarios, list them in `covered-scenarios.txt`, run them locally
- [x] 5.2 Update `docs/features/events.md` (minimum participants, spec link to the change) and verify `zensical build --strict`
- [ ] 5.3 Take screenshots of the form and event page for the pull request

## Workflow follow-up

- AI review, person tries the pull request and confirms, then archive (`/openspec-archive-change`) and update the spec link in `docs/features/events.md` to `openspec/specs/`.
