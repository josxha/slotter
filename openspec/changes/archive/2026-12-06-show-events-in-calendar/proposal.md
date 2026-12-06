## Why

Events are part of daily work for organizers, not an administration task. In the booking calendar, the bookings of an event show the responsible user, so viewers cannot tell which event uses a resource.

## What Changes

- "Events" becomes a top-level navigation entry (after "My bookings"), still only for users with "Manage events". It leaves the administration group.
- Bookings and blocked times of an event show the event name in the booking calendar, for every viewer.
- Selecting such an entry opens the event page if the viewer may view the event (today: "Manage events"). Otherwise the entry behaves as before: own bookings open their details page, other entries do not open.
- Out of scope: a booking button on the event page and viewing events without "Manage events"; both come with event registration.

## Capabilities

### Modified Capabilities

- `event-management-ui`: navigation entry.
- `booking-calendar`: events in the grid, details rule.

## Impact

- `NavMenu.razor`, `AdminNavGroup.razor`.
- `BookingCalendarService`, `CalendarEntry` (`EventId`, `EventName`), `BookingCalendar.razor`.
- Docs: `docs/features/events.md`, `docs/features/booking-calendar.md`; `AGENTS.md` rule on management pages.
