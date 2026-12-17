## Why

Holders of "Book for others" change bookings of other users, but not their own: every own booking is rejected with "own bookings cannot be changed; cancel and book again". Staff who book for themselves have to cancel and book again, which can lose the slot to someone else and, after the cancellation deadline, is not possible at all.

## What Changes

- Holders of "Book for others" (`Administrator` included) change their own bookings under the same rules as bookings of other users.
- Users without "Book for others" still cannot change their own bookings.
- The details page shows "Edit" for own bookings of holders of "Book for others".

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `bookings`: change a booking.
- `booking-ui`: cancel and edit from the details page.

## Impact

- `BookingPolicy.ChangeProblem`, booking edit page.
- Unit and integration tests for the change rule.
- Docs: bookings feature page.
