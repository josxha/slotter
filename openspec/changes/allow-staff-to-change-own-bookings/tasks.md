## 1. Permissions

- [x] 1.1 `Permissions.GrantedBy`: "Book resources" is granted by "Book resources" or "Book for others"; `PermissionStore.HasPermissionAsync` uses it; verified by `PermissionStoreTests`
- [x] 1.2 Holders of only "Book for others" book for themselves; verified by `BookingServiceTests.Staff_without_book_resources_book_for_themselves`
- [x] 1.3 Permission descriptions (en, de) state that "Book for others" includes "Book resources"
- [x] 1.4 `/book` and the "Book" entry need "Book resources" or "Book for others"; verified by the acceptance scenario "booking-ui: User without booking permission"

## 2. Change rule

- [x] 2.1 `BookingPolicy.ChangeProblem` returns `OwnBookingCannotBeChanged` only for own bookings of actors without "Book for others" and `Administrator`; verified by `BookingPolicyTests` (own booking of staff allowed, own booking of other users rejected)
- [x] 2.2 Staff change an own booking through `BookingService`, checked like a new booking and with recomputed price; verified by `BookingServiceTests.Staff_changes_an_own_booking_and_price_is_recomputed`
- [x] 2.3 Booking details offer "Edit" for own bookings of staff; verified by `BookingServiceTests.Staff_changes_an_own_booking_and_price_is_recomputed` (`CanChange`) and the acceptance scenario "booking-ui: Own booking of staff"

## 3. Docs

- [x] 3.1 `docs/features/bookings.md` and `docs/features/resources.md`: "Book for others" includes "Book resources"; staff change their own bookings
