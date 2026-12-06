## 1. Domain and data

- [ ] 1.1 Entities `Event`, `EventResource`, `BlockedTime.EventId`, `Booking.EventId`, DbSets, migration `AddEvents` (verified by every database test, which applies all migrations)
- [ ] 1.2 Validation: name, description, end after start, places 1–999, instances 1–99, responsible active, reason on cancel (verified by `EventServiceTests.Validation`)

## 2. Service

- [ ] 2.1 `EventService`: list with filters, get, save with availability check (D2) and keep/cancel choices (D3), bookings per used instance and blocked time per blocked resource, `ChangedAt` version, no change after end (verified by `EventServiceTests`: odd times saved, booking rejected during event, partial instances, blocked by out-of-order blocked time, second event rejected, conflict keep/cancel with cancellation email naming the event, move frees old period, changed in the meantime, ended event rejected)
- [ ] 2.2 Cancel with reason frees resources; delete only cancelled or ended (verified by `EventServiceTests.Cancel_and_delete`)
- [ ] 2.3 `BlockedTimeService` rejects save, end now and delete of event blocked times; list marks them with event name (verified by `BlockedTimeServiceTests.Event_blocked_times_read_only`)
- [ ] 2.3a Event bookings: price 0, access, self-booking and opening hours of the responsible user checked (odd times allowed), fee stored, no booking emails or booking events, direct cancel/change rejected, responsible change moves bookings, kept on account deletion (verified by `EventServiceTests.Event_bookings`)
- [ ] 2.4 Emails `EventAssigned`, `EventCancelled` to the responsible user when another user acts (verified by `EventServiceTests.Emails`)
- [ ] 2.5 Event log entries created/changed/cancelled/deleted with resx en/de (verified by `EventServiceTests.Event_log_entries`)
- [ ] 2.6 Resource deletion records "event changed"; account deletion keeps events with "deleted user" (verified by `EventServiceTests.Deleted_resource_and_account`)

## 3. UI

- [ ] 3.1 Permission `ManageEvents` with resx name and description, admin nav entry (verified by the catalog test in `RoleRulesTests` and manually in the navigation)
- [ ] 3.2 List `/events` with filters, running marker, copy, cancel dialog, delete (verified manually with Playwright, en and de)
- [ ] 3.3 Form with minute times, responsible user search, "Uses" and "Blocks" resource selections with group selection and instances per resource, read-only for ended or cancelled events, copy via `?copy=` (verified manually with Playwright)
- [ ] 3.4 Shared `BookingConflictDialog` for blocked times and events (verified manually with Playwright on both forms)
- [ ] 3.5 Blocked time list and booking lists/details show "Event: name" read-only, link with "Manage events", no cancel/edit for event bookings (verified manually with Playwright)
- [ ] 3.6 resx en/de for all new strings (verified by `ResourceTests`)

## 4. Docs

- [ ] 4.1 `docs/features/events.md`, `blocked-times.md`, `bookings.md`, `roles.md` (permission), `docs/features/index.md`, `docs/index.md` card, README feature list, `zensical.toml` nav (verified by `zensical build --strict`)
- [ ] 4.2 Decision log entry for D1 and D2 in `docs/development/decisions.md`

## Workflow follow-up

- [ ] AI code review, then archive the change and switch doc spec links to `openspec/specs/`.
