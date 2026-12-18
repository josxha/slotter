## Why

Event registrations have a payment mark; bookings have none. Staff need to see and set whether a booking is paid, and later online payments may need several attempts per booking (#55).

## What Changes

- Bookings with a total above 0 have a payment status "paid" or "not paid" (default), set by holders of "Book for others" with time and acting user, like the payment mark of event registrations.
- Every change of the status is kept as a payment entry (status, time, user), so later online payment attempts fit the same record.
- The details page and both booking lists show the status; "All bookings" filters by it.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `bookings`: new requirement "Payment status".
- `booking-ui`: new requirement "Payment status on booking pages".

## Impact

- Common payment entity for bookings and event registrations (the registration payment mark moves onto it; behavior unchanged); migration.
- Booking details page, lists, filter; history and event log entries.
- `docs/features/` booking pages.
