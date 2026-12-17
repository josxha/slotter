## Why

Users need the booking ID, e.g. for a cost centre form, but booking lists do not show it, and intervals are formatted differently per booking (#50). On the booking page, a start time whose end lies on another day is hard to read, and every event or blocked time in the shown range is a warning even if it does not affect the selected time (#49).

## What Changes

- Booking lists ("My bookings", "All bookings") show the booking ID; "All bookings" finds a booking by its ID (#50).
- Booking lists show every interval in one short format: date, start and end time in the format of the UI language, plus the end date for bookings over several days (#50).
- On the booking page, a start time whose end is on another day shows the end with weekday and date, without year (#49).
- Blocked times and events above the booking page are shown as information. They become a warning only when they conflict with the selected time (#49).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `booking-ui`: new requirements "Booking ID and interval in lists", "Start times over several days" and "Notices on the booking page".

## Impact

- `MyBookings.razor`, `AllBookingsList.razor`, `BookingFormat` (list interval), `BookingWizard.razor` (start time label, notice severity), `BookingService` query for ID search.
- New acceptance scenarios; `docs/features/` booking pages.
