## Why

In the day view, previous and next stop on days on which nothing is open, e.g. weekends. Open calendars show old data until the page is reloaded, so users select times that were booked meanwhile.

## What Changes

- Day view: previous and next skip days on which no shown resource is open for any role and nothing is booked. Today and the date picker still show any day.
- Open calendars reload after a change to bookings, blocked times, resources, opening hours, roles or users, and once a minute for the passing time. The update uses the existing Blazor Server connection; no polling from the browser.
- New `DataChanges` service: reports the entity types written by committed database commands. The query cache invalidation (decision 027) uses it instead of its own command interceptor.

## Capabilities

### Modified Capabilities

- `booking-calendar`: day navigation skips closed days; live updates.

## Impact

- `Slotter/Data/DataChanges.cs` (new), `QueryCache.cs` (invalidator subscribes to `DataChanges`), `Program.cs` and test fixture (`UseDataChanges`).
- `BookingCalendarService.NextOpenDayAsync`, `Affects`; `BookingCalendar.razor` (timer and subscription).
- Docs: `docs/features/booking-calendar.md`, decision 031.
- No schema change.
