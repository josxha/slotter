## Why

Users need the booking ID, e.g. for a cost centre form, but no booking page shows it, and intervals are formatted differently per booking (#50). On the booking page, a start time whose end lies on another day is hard to read, and every event or blocked time in the shown range is a warning even if it does not affect the selected time (#49).

## What Changes

- "All bookings" shows the booking ID and finds a booking by its ID; "My bookings" does not show it. The booking details page shows the ID to everyone who may open it (#50).
- Booking lists show every interval in one short format: date, start and end time in the format of the UI language, plus the end date for bookings over several days (#50).
- On the booking page, a start time whose end is on another day shows the end with weekday and date, without year (#49).
- Blocked times and events above the booking page are shown as information. They become a warning only when they overlap the selected time of the resource being booked; for "any" of a group, only the chosen resource counts (#49).
- The booking page no longer shows blocked times that leave an instance of the resource free (#49).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `booking-ui`: new requirements "Booking ID and interval in lists", "Start times over several days" and "Notices on the booking page"; "Blocked times on the booking page" shows only blocked times of all instances.

## Impact

- `MyBookings.razor`, `AllBookingsList.razor`, `BookingDetailsPage.razor` (ID row), `BookingFormat` (list interval), `BookingWizard.razor` (start time label, notice severity), `BookingService` query for ID search and blocked-time notices.
- New acceptance scenarios; `docs/features/` booking pages.
