## 1. Domain and persistence

- [x] 1.1 Entities `Booking`, `BookingItem`, `BookingItemValue`, `BookingAttributeValue`, configuration in `ApplicationDbContext`, migration `AddBookings` (verified by `DatabaseMigrationTests` applying all migrations)
- [x] 1.2 `BookingConflicts.Check` (verified by `BookingConflictsTests`: already booked, adjacent, second instance free, instances full at one moment, instances free at every moment)
- [x] 1.3 `BookingsOptions` (`ReminderLeadMinutes` ≥ 0, `Attributes`) validated on start (verified by `ConfigurationTests`: duplicate key, invalid key, select without choices, invalid URL)
- [x] 1.4 `BookingAttributeRules` (verified by `BookingAttributeRulesTests`: required checkbox not checked, required select, value not a choice, text too long, label per culture)

## 2. Booking service

- [x] 2.1 `BookingService.CheckAsync`: rule check per resource with resource name, resource twice, note length, start in the past, attributes, conflicts (verified by `BookingServiceTests`, one test per scenario in specs/bookings)
- [x] 2.2 `BookingService.CreateAsync` with `BEGIN IMMEDIATE`, price snapshot, event `Booking.Created` (verified by `BookingServiceTests`: two resources, price with material, price changed later, attribute definition removed, event; `Concurrent_requests_for_last_instance` with two parallel calls on a file database)
- [x] 2.3 `GetBookableResourcesAsync` and `GetAsync` with visibility rule (verified by `BookingServiceTests`: only bookable resources, foreign booking returns null)
- [x] 2.4 Resource deletion removes bookings without items; value deletion keeps snapshots (verified by `BookingServiceTests`: resource of a two-resource booking deleted, delete a booked resource, value deleted)
- [x] 2.5 `BookingDeletionParticipant` (verified by `BookingServiceTests`: bookings of deleted accounts, keep and delete)

- [x] 2.6 `BookingPolicy` (pure) for cancel and change (verified by `BookingPolicyTests`: within the deadline, deadline passed, self-cancellation disabled, several resources, staff cancels after the deadline, own booking cannot be changed)
- [x] 2.7 `BookingService.CancelAsync` and `ChangeAsync` with events (verified by `BookingServiceTests`: cancelled booking frees the resource, staff extends a running booking, change into a conflict, log cancellation)
- [x] 2.8 `Resource.CancellationDeadlineMinutes` with validation and default (verified by `ResourceRulesTests`: deadline out of range; `BookingServiceTests`: default for new resources; `DatabaseMigrationTests`: existing resources get the default)

## 3. Emails

- [x] 3.1 Email types and resx templates en/de for confirmation and reminder (verified by `BookingEmailTests`: German booking, booked by someone else, HTML encoding of the note in confirmation for oneself)
- [x] 3.2 Confirmation after commit, failure does not undo (verified by `BookingEmailTests`: confirmation for oneself, delivery fails, email disabled)
- [x] 3.3 Change and cancellation emails (verified by `BookingEmailTests`: cancelled by staff)
- [x] 3.4 `BookingReminderService` with `TimeProvider` (verified by `BookingEmailTests`: reminder the day before, booked shortly before the start, reminder switched off, server was down, email disabled, start moved, cancelled booking)

## 4. UI

- [x] 4.1 `/book` and nav entry "Book" with policy `BookResources` (verified manually with Playwright: user without permission)
- [x] 4.2 `/book`: resource selection with group filter and preselection, slot-grid times, options, note, reminder, attribute fields with link, live check, price (verified manually with Playwright, en and de, screenshots)
- [x] 4.3 `/bookings/{id}` details page with success message (verified manually with Playwright)
- [x] 4.4 Resource delete dialog names the number of bookings; cancellation deadline in the resource form (verified manually with Playwright)
- [x] 4.5 resx en/de for all new strings, events and violations (verified by build and manual check in en and de)
- [x] 4.6 `/bookings` with tabs and "show cancelled"; cancel dialog and `/bookings/{id}/edit` (verified manually with Playwright)

## 5. Docs

- [x] 5.1 `docs/user-guide/bookings.md` with spec links, entry in `zensical.toml` and user guide index (verified by `zensical build --strict`)
- [x] 5.2 `docs/operations/configuration.md`: section `Bookings` with attribute examples (terms of use, paid via) (verified by review)
- [x] 5.3 Decision log entry, README feature list (verified by review)

## 6. Code review

- [x] 6.1 Form resources and option values follow the user the booking is for (verified by `BookingServiceTests`: only bookable resources are listed, form values follow the user the booking is for)
- [x] 6.2 Change rejected if the booking changed since the form was opened (verified by `BookingServiceTests.Change_after_a_change_by_someone_else_is_rejected`)
- [x] 6.3 Reminder claimed before sending; lead time read per tick (verified by `BookingEmailTests`: change or cancel during a reminder send is not overwritten, lead time is read on every run)
- [x] 6.4 Running slot bookable (verified by `BookingServiceTests.Start_in_an_ended_slot_rejected_running_slot_allowed`)
- [x] 6.5 Resource deletion notifies users of upcoming bookings (verified by `BookingEmailTests.Deleting_a_resource_notifies_users_of_upcoming_bookings`)
- [x] 6.6 `BEGIN IMMEDIATE` makes a request wait for another writer (verified by `BookingServiceTests.Booking_waits_for_another_writer_and_sees_its_booking`, fails with a deferred transaction)
