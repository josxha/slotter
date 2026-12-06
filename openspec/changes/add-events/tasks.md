## 1. Domain and data

- [x] 1.1 Entities `Event`, `EventResource`, `BlockedTime.EventId`, `Booking.EventId`, DbSets, migration `AddEvents` (verified by every database test, which applies all migrations)
- [x] 1.2 Validation: name, description, end after start, places 1–999, fee, instances 1–99 and at most those of the resource, responsible active, reason on cancel (verified by `EventServiceTests.Validation`, `Validation_of_resources_and_responsible`, `Instances_at_most_those_of_the_resource`, `Responsible_must_be_active`, `Cancel_frees_resources`)

## 2. Service

- [x] 2.1 `EventService`: list with filters, get, save with availability check (D2) and keep/cancel choices (D3), bookings per used instance and blocked time per blocked resource, `ChangedAt` version, no change after end (verified by `EventServiceTests`: `Create_books_used_and_blocks_other_resources`, `Blocked_time_makes_resource_unavailable`, `Other_event_makes_resource_unavailable_but_not_ordinary_bookings`, `Conflicting_bookings_are_kept_or_cancelled`, `Change_moves_bookings_and_blocked_times`, `Change_of_modes_and_instances`, `Change_checks_version_and_end`, `Start_in_the_past_only_if_unchanged`, `List_filters`, `Without_permission`)
- [x] 2.2 Cancel with reason frees resources; delete only cancelled or ended (verified by `EventServiceTests.Cancel_frees_resources`, `Delete_only_cancelled_or_ended`)
- [x] 2.3 `BlockedTimeService` rejects save, end now and delete of event blocked times; list marks them with event name; blocked times do not list event bookings as affected (D9) (verified by `EventServiceTests.Event_bookings_and_blocked_times_change_only_through_the_event`)
- [x] 2.3a Event bookings: price 0, access, self-booking and opening hours of the responsible user checked (odd times allowed), no booking emails or booking events, direct cancel/change rejected, ordinary bookings rejected while the event uses the last instance, responsible change moves bookings, kept on account deletion (verified by `EventServiceTests.Used_resource_outside_the_responsible_users_opening_hours`, `Used_resource_without_access`, `Blocked_resource_ignores_opening_hours_and_access`, `Odd_times_inside_opening_hours`, `Ordinary_booking_rejected_while_event_uses_the_resource`, `Event_bookings_and_blocked_times_change_only_through_the_event`, `Deleting_the_responsible_account_keeps_events_and_bookings`)
- [x] 2.4 Emails `EventAssigned`, `EventCancelled` to the responsible user when another user acts (verified by `EventServiceTests.Create_books_used_and_blocks_other_resources`, `No_email_when_the_actor_is_responsible`, `Change_moves_bookings_and_blocked_times`, `Cancel_frees_resources`)
- [x] 2.5 Event log entries created/changed/cancelled/deleted with resx en/de (verified by the same tests and `Delete_only_cancelled_or_ended`)
- [x] 2.6 Resource deletion records "event changed"; account deletion keeps events with "deleted user" (verified by `EventServiceTests.Deleting_a_resource_removes_it_from_events`, `Deleting_the_responsible_account_keeps_events_and_bookings`)

## 3. UI

- [x] 3.1 Permission `ManageEvents` with resx name and description, admin nav entry (verified by the catalog test in `RoleRulesTests` and manually in the navigation)
- [x] 3.2 List `/events` with filters, running marker, copy, cancel dialog, delete (verified manually with Playwright, en and de)
- [x] 3.3 Form with minute times, responsible user search, "Uses" and "Blocks" resource selections with group selection and instances per resource, read-only for ended or cancelled events, copy via `?copy=` (verified manually with Playwright)
- [x] 3.4 Shared `BookingConflictPanel` for blocked times and events (verified manually with Playwright on the event form; blocked time form uses the same component)
- [x] 3.5 Blocked time list and booking lists/details show "Event: name" read-only, link with "Manage events", no cancel/edit for event bookings (verified manually with Playwright)
- [x] 3.6 resx en/de for all new strings (verified by `ResourceTests`)

## 4. Docs

- [x] 4.1 `docs/features/events.md`, `blocked-times.md`, `bookings.md`, `roles.md` (permission), `docs/features/index.md`, `docs/index.md` card, README feature list, `zensical.toml` nav (verified by `zensical build --strict` in CI)
- [x] 4.2 Decision log entry 031 in `docs/development/decisions.md`

## Workflow follow-up

- [ ] AI code review, then archive the change and switch doc spec links to `openspec/specs/`.
