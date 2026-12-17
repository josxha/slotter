## 1. Change rule

- [x] 1.1 `BookingPolicy.ChangeProblem` returns `OwnBookingCannotBeChanged` only for own bookings of actors without "Book for others" and `Administrator`; verified by `BookingPolicyTests` (own booking of staff allowed, own booking of other users rejected)
- [x] 1.2 Staff change an own booking through `BookingService`, checked like a new booking and with recomputed price; verified by `BookingServiceTests.Staff_changes_an_own_booking_and_price_is_recomputed`
- [x] 1.3 Booking details offer "Edit" for own bookings of staff; verified by `BookingServiceTests.Staff_changes_an_own_booking_and_price_is_recomputed` (`CanChange`); the edit page shows the form instead of the "own bookings" message

## 2. Docs

- [x] 2.1 `docs/features/bookings.md`: staff change their own bookings too; spec links point to this change until it is archived
