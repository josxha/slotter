## 1. Change rule

- [ ] 1.1 `BookingPolicy.ChangeProblem` returns `OwnBookingCannotBeChanged` only for own bookings of actors without "Book for others" and `Administrator`; verified by `BookingPolicyTests` (own booking of staff allowed, own booking of other users rejected)
- [ ] 1.2 Staff change an own booking through `BookingService`, checked like a new booking and with recomputed price; verified by a `BookingServiceTests` integration test
- [ ] 1.3 Booking details offer "Edit" for own bookings of staff; verified by a `BookingServiceTests` test on `BookingDetails.MayChange`, and the edit page shows the form instead of the "own bookings" message

## 2. Docs

- [ ] 2.1 `docs/features/bookings.md`: staff change their own bookings too; spec links point to this change until it is archived
