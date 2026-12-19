## 1. Lists

- [x] 1.1 `BookingFormat.ShortInterval` with unit tests (same day, over days, midnight end; de and en)
- [x] 1.2 Short interval in "My bookings" and "All bookings"; ID column in "All bookings" only; ID search in the query with a service test
- [x] 1.3 ID row on the booking details page; bUnit tests for the ID in both lists and on the details page; verified by bindings for the six "Booking ID and interval in lists" scenarios

## 2. Booking page

- [x] 2.1 Start time label with weekday and date without year (unit tests for de and en); verified by the "Two-day lending" scenario
- [x] 2.2 Notice severity from the selection; verified by "Notice without conflict"
- [x] 2.3 Notices only for blocked times of all instances; warning only for the resource of the booking (unit, service and bUnit tests); verified by "One of two printers blocked" and "Blocked resource of the group not chosen"

## 3. Docs

- [x] 3.1 Update `docs/features/` booking pages (ID, notices)

## Workflow follow-up

- Human review, then `openspec archive refine-booking-pages` and spec links in `docs/` to `openspec/specs/`.
