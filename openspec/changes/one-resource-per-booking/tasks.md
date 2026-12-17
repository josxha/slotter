## 1. Data model and migration

- [ ] 1.1 Move resource, name, price and values onto `Booking`; remove `BookingItem`; EF Core migration `OneResourcePerBooking` with data split; verified by a migration test that seeds a two-resource booking before the migration and finds two bookings after it (first keeps the ID, attributes, history and prices copied)
- [ ] 1.2 Decision log entry superseding the several-resources part of 023

## 2. Services

- [ ] 2.1 `BookingService`, policy, conflicts, price, cancellation deadline, change and history on one resource; reject no or several resources; verified by unit/integration tests and the service-level acceptance steps for `bookings`
- [ ] 2.2 Resource deletion deletes its bookings with cancellation email; verified by "Resource of a two-resource booking deleted" and "Resource deleted"
- [ ] 2.3 Emails, data cleanup, user deletion and event bookings on the new model; existing tests pass

## 3. UI

- [ ] 3.1 Booking page: one resource or one "any" of a group; edit form with one resource; verified by booking-ui acceptance scenarios ("Any of a group", "Booking form fields", "Resource selection")
- [ ] 3.2 Calendar: one row per booking; details page and lists show one resource; verified by existing booking-calendar and booking-ui scenarios
- [ ] 3.3 Update `docs/features/` booking pages and README feature text if it mentions several resources

## Workflow follow-up

- Human review, then `openspec archive one-resource-per-booking` and spec links in `docs/` to `openspec/specs/`.
