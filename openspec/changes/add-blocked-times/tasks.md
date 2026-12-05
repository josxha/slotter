## 1. Domain and data

- [ ] 1.1 Entities `BlockedTime`, `BlockedTimeResource`, DbSets, migration `AddBlockedTimes` (verified by `DatabaseMigrationTests`)
- [ ] 1.2 `BlockedTimeConflicts.Find` (verified by `BlockedTimeConflictsTests`: full block over booking, partial block with free instance, two partial blocks, open end, adjacent intervals)
- [ ] 1.3 Blocked intervals in `ConflictsAsync` and `SlotResource.Booked`, conflict text with period and reason, unchanged items in `ChangeAsync` skip blocked times (verified by `BookingServiceTests`: book into block, administrator blocked, partial block, note change of kept booking saved, move rejected; `BookingSlotsTests`: no start in blocked period)

## 2. Service

- [ ] 2.1 `BlockedTimeService`: list with filters, validate, save with decisions under write lock, end now, delete, `RowVersion` (verified by `BlockedTimeServiceTests`: validation messages, keep/cancel, changed conflict set returns new list and saves nothing, cancelled booking has history entry and cancellation email with reason, end now, concurrent edit rejected)
- [ ] 2.2 Events created/changed/deleted with resx templates en/de (verified by `BlockedTimeServiceTests` reading the event log)
- [ ] 2.3 Resource deletion removes blocked-time rows; user deletion participant clears creator (verified by `ResourceServiceTests` and `UserAdminServiceTests`)
- [ ] 2.4 Cancellation email names period and reason (verified by `BookingEmailTests`)

## 3. UI

- [ ] 3.1 Permission `ManageBlockedTimes` with resx name and description, nav entry (verified by a catalog test in `RoleServiceTests` and manually in the navigation)
- [ ] 3.2 List page with filters and running marker, form with resource/group selection, "until further notice", instances, reason (verified manually with Playwright, en and de)
- [ ] 3.3 Conflict dialog with keep/cancel per booking, "cancel all", abort (verified manually with Playwright)
- [ ] 3.4 Booking page note for blocked times of selected resources (verified by `BookingServiceTests` for `GetBlockedTimesAsync` and manually with Playwright)
- [ ] 3.5 resx en/de for all new strings (verified by comparing en and de keys in a unit test)

## 4. Docs

- [ ] 4.1 `docs/user-guide/blocked-times.md`, `bookings.md` (blocked times on the booking page), `roles.md` (permission), `zensical.toml` nav, README feature list (verified by `zensical build --strict`)
- [ ] 4.2 Decision log entry for D2 and D5 in `docs/development/decisions.md`

## Workflow follow-up

- AI code review, then archive the change and switch doc spec links to `openspec/specs/`.
