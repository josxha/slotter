## Why

Users cannot see how busy the resources are. The booking page shows free start times for a chosen duration only, and the list "All bookings" is limited to holders of "View bookings". A day view with all resources lets users find a free time before they start booking, and lets staff see who uses which resource.

## What Changes

- New page `/calendar` "Calendar" for all signed-in users, with a navigation entry.
- One day per view: resources as rows, the hours of the day as columns. Navigation to the previous and next day, today and a date picker.
- Group filter chips above the grid, as on the booking page. Date and groups are kept in the URL.
- A resource with several instances gets one lane per instance; overlapping bookings and blocked instances use different lanes.
- Closed periods (outside the opening hours that apply to the viewer) and past time are shaded; blocked times show their reason.
- Privacy: users without "View bookings" see other bookings only as "Booked", without user, note or other details. Their own bookings are marked and open the details page. Holders of "View bookings" and administrators see the name of the user each booking is for and open every booking.
- The resource name links to the booking page with the resource preselected when the viewer may book it.

## Capabilities

### New Capabilities

- `booking-calendar`: day calendar of resources with bookings and blocked times, filter, navigation and what each user sees.

### Modified Capabilities

None.

## Impact

- New `Slotter/Bookings/BookingCalendarService` and `CalendarLanes` (lane assignment, no EF Core), page `Components/Pages/Bookings/BookingCalendar.razor`, `NavMenu`, resx en/de.
- No schema change.
- Docs: `docs/features/booking-calendar.md`, `docs/features/index.md`, `docs/index.md` cards, README feature list, `zensical.toml`.
- Out of scope: week and month views, access without sign-in, booking by clicking a free cell, calendar subscriptions (iCal), dashboard.
