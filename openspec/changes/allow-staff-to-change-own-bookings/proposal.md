## Why

Holders of "Book for others" change bookings of other users, but not their own: every own booking is rejected with "own bookings cannot be changed; cancel and book again". Staff who book for themselves have to cancel and book again, which can lose the slot to someone else and, after the cancellation deadline, is not possible at all. Staff are trusted without a second person checking their own bookings.

A role with "Book for others" but without "Book resources" cannot book for oneself at all, so such staff could neither book nor change own bookings.

## What Changes

- "Book for others" includes "Book resources": holders book for themselves too.
- Holders of "Book for others" (`Administrator` included) change their own bookings under the same rules as bookings of other users.
- Users without "Book for others" still cannot change their own bookings.
- The details page shows "Edit" for own bookings of holders of "Book for others".
- The navigation entry "Book", `/book` and "Book a resource" on the home page are available with "Book for others" alone.
- Permission descriptions on the role pages state that "Book for others" includes "Book resources".

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `bookings`: change a booking.
- `booking-ui`: navigation entry and page access; cancel and edit from the details page.
- `resources`: self-booking permission.
- `home-page`: actions on the home page.

## Impact

- `Permissions.GrantedBy`, `PermissionStore.HasPermissionAsync`, `BookingPolicy.ChangeProblem`.
- Permission descriptions (en, de).
- Unit, integration and acceptance tests.
- Docs: bookings and resources feature pages.
