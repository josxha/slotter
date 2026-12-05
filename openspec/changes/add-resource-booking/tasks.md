## 1. Domain and persistence

- [ ] 1.1 Entities `Booking`, `BookingItem`, `BookingItemValue`, `BookingAttributeValue`, configuration in `ApplicationDbContext`, migration `AddBookings` (verified by `DatabaseMigrationTests` applying all migrations)
- [ ] 1.2 `BookingConflicts.Check` (verified by `BookingConflictsTests`: already booked, adjacent, second instance free, instances full at one moment, instances free at every moment)
- [ ] 1.3 `BookingsOptions` (`ReminderLeadMinutes` ≥ 0, `Attributes`) validated on start (verified by `ConfigurationTests`: duplicate key, invalid key, select without choices, invalid URL)
- [ ] 1.4 `BookingAttributeRules` (verified by `BookingAttributeRulesTests`: required checkbox not checked, required select, value not a choice, text too long, label per culture)

## 2. Booking service

- [ ] 2.1 `BookingService.CheckAsync`: rule check per resource with resource name, resource twice, note length, start in the past, attributes, conflicts (verified by `BookingServiceTests`, one test per scenario in specs/bookings)
- [ ] 2.2 `BookingService.CreateAsync` with `BEGIN IMMEDIATE`, price snapshot, event `Booking.Created` (verified by `BookingServiceTests`: two resources, price with material, price changed later, attribute definition removed, event; `Concurrent_requests_for_last_instance` with two parallel calls on a file database)
- [ ] 2.3 `GetBookableResourcesAsync` and `GetAsync` with visibility rule (verified by `BookingServiceTests`: only bookable resources, foreign booking returns null)
- [ ] 2.4 Resource deletion removes bookings without items; value deletion keeps snapshots (verified by `BookingServiceTests`: resource of a two-resource booking deleted, delete a booked resource, value deleted)
- [ ] 2.5 `BookingDeletionParticipant` (verified by `UserAdminServiceTests`: keep bookings, delete bookings)

- [ ] 2.6 `BookingPolicy` (pure) for cancel and change (verified by `BookingPolicyTests`: within the deadline, deadline passed, self-cancellation disabled, several resources, staff cancels after the deadline, own booking cannot be changed)
- [ ] 2.7 `BookingService.CancelAsync` and `ChangeAsync` with events (verified by `BookingServiceTests`: cancelled booking frees the resource, staff extends a running booking, change into a conflict, log cancellation)
- [ ] 2.8 `Resource.CancellationDeadlineMinutes` with validation and default (verified by `ResourceRulesTests`: deadline out of range; `ResourceServiceTests`: default for new resources)

## 3. Emails

- [ ] 3.1 Email types and resx templates en/de for confirmation and reminder (verified by `BookingEmailTests`: German booking, booked by someone else, HTML encoding of the note)
- [ ] 3.2 Confirmation after commit, failure does not undo (verified by `BookingEmailTests`: confirmation for oneself, delivery fails, email disabled)
- [ ] 3.3 Change and cancellation emails (verified by `BookingEmailTests`: cancelled by staff)
- [ ] 3.4 `BookingReminderService` with `TimeProvider` (verified by `BookingReminderTests`: reminder the day before, booked shortly before the start, reminder switched off, server was down, email disabled, start moved, cancelled booking)

## 4. UI

- [ ] 4.1 Policy `CanBook`, nav entry "Book" (verified by `PermissionTests` and manually with Playwright: user without permission)
- [ ] 4.2 `/book`: resource selection with group filter and preselection, slot-grid times, options, note, reminder, attribute fields with link, live check, price (verified manually with Playwright, en and de, screenshots)
- [ ] 4.3 `/bookings/{id}` details page with success message (verified manually with Playwright)
- [ ] 4.4 Resource delete dialog names the number of bookings; cancellation deadline in the resource form (verified manually with Playwright)
- [ ] 4.6 `/bookings` with tabs and "show cancelled"; cancel dialog and `/bookings/{id}/edit` (verified manually with Playwright)
- [ ] 4.5 resx en/de for all new strings, events and violations (verified by build and manual check in en and de)

## 5. Docs

- [ ] 5.1 `docs/user-guide/bookings.md` with spec links, entry in `zensical.toml` and user guide index (verified by `zensical build --strict`)
- [ ] 5.2 `docs/operations/configuration.md`: section `Bookings` with attribute examples (terms of use, paid via) (verified by review)
- [ ] 5.3 Decision log entry, README feature list (verified by review)
