## 1. Data model and migration

- [x] 1.1 Move resource, name, price and values onto `Booking`; remove `BookingItem`; EF Core migration `OneResourcePerBooking` that deletes bookings with several resources and moves the single item onto the booking; verified by a migration test (two-resource booking gone, single-resource booking keeps ID, price and values)
- [x] 1.2 Decision log entry superseding the several-resources part of 023

## 2. Services

- [x] 2.1 `BookingService`, policy, conflicts, price, cancellation deadline, change and history on one resource (the booking input takes exactly one resource); verified by unit/integration tests and the service-level acceptance steps for `bookings`
- [x] 2.2 Resource deletion deletes its bookings with cancellation email; verified by "Booking of another resource stays" and "Upcoming booking deleted"
- [x] 2.3 Emails, data cleanup, user deletion and event bookings on the new model; existing tests pass

## 3. Cleanup

- [x] 3.1 Remove code, tests, acceptance steps and resx keys that only served several resources per booking (combined slot grid, longest deadline, all-or-nothing save, partial deletion); `covered-scenarios.txt` without the removed scenarios

## 4. UI

- [x] 4.1 Booking page: one resource or one "any" of a group; edit form with one resource; verified by booking-ui acceptance scenarios ("Any of a group", "Booking form fields", "Resource selection")
- [x] 4.2 Calendar: one row per booking; details page and lists show one resource; verified by existing booking-calendar and booking-ui scenarios
- [x] 4.3 Update `docs/features/` booking pages, README and decision 023 references so nothing describes several resources per booking

## Workflow follow-up

- Human review, then `openspec archive one-resource-per-booking`, update the purpose line of `openspec/specs/bookings/spec.md` ("one resource"), and spec links in `docs/` to `openspec/specs/`.
