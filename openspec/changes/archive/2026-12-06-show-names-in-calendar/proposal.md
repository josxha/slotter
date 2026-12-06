## Why

Holders of "View bookings" see names on all bookings except their own, which show "My booking". In a desk role the name is more useful, and the own booking is already recognizable by its colour.

## What Changes

- Holders of "View bookings" and administrators see the user's name on every booking, including their own. Own bookings keep their own colour.
- Users without "View bookings" keep "My booking" on their own bookings, which separates them from other users' "Booked" entries.

## Capabilities

### Modified Capabilities

- `booking-calendar`: names on own bookings for viewers.

## Impact

- `BookingCalendarService` (user name on own entries for viewers), `BookingCalendar.razor` (label). Docs: `docs/features/booking-calendar.md`.
