## Why

Users cannot see how busy the resources are. The booking page shows free start times for a chosen duration only, and the list "All bookings" is limited to holders of "View bookings". A day view with all resources lets users find a free time before they start booking, and lets staff see who uses which resource.

## What Changes

- New page `/calendar` "Calendar" for all signed-in users, with a navigation entry.
- Day or week view: resources as rows, the hours of the day as columns; the week view stacks one grid per day on which a resource is open for any role. Navigation to the previous and next day or week, today and a date picker.
- Group filter chips above the grid, as on the booking page. Date, view and groups are kept in the URL.
- Compact rows: bookings and blocked instances of a resource use as few rows as possible; resources with several instances get one free row "LS200 (2×)" with the number of instances unused that day, so free capacity is visible and there is always a row to select from.
- Closed periods (outside the opening hours that apply to the viewer) and past time are shaded; blocked times show their reason.
- Privacy: users without "View bookings" see other bookings only as "Booked", without user, note or other details. Their own bookings are marked and open the details page. Holders of "View bookings" and administrators see the name of the user each booking is for and open every booking.
- The resource name links to the booking page with the resource preselected when the viewer may book it.
- Click a free slot or drag from a start slot to an end slot in a row the viewer may book: the booking page opens with resource, day, start and duration preselected at the details step. Taken in the meantime: the start times of that day are shown.

## Capabilities

### New Capabilities

- `booking-calendar`: day and week calendar of resources with bookings and blocked times, filter, navigation and what each user sees.

### Modified Capabilities

- `booking-ui`: the booking page accepts a preselected interval (`start`, `end`).

## Impact

- New `Slotter/Bookings/BookingCalendarService` and `CalendarLayout` (rows, range, slots, selection; no EF Core), page `Components/Pages/Bookings/BookingCalendar.razor`, `NavMenu`, resx en/de, query parameters in `Book.razor`/`BookingWizard.razor`, small JS module for pointer drag.
- Decision log entry 030.
- No schema change.
- Docs: `docs/features/booking-calendar.md`, `docs/features/index.md`, `docs/index.md` cards, README feature list, `zensical.toml`.
- Out of scope: month view, days side by side, access without sign-in, calendar subscriptions (iCal), dashboard.
