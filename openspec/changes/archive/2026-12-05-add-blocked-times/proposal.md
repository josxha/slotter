## Why

Resources are sometimes unusable for a period: a machine is broken, in maintenance or used for an event for a few hours. Today staff can only book the resource themselves to block it. Such a booking needs a user, does not say why the resource is unavailable and does not deal with bookings that already exist in the period.

## What Changes

- New entity "blocked time": one or more resources, start, optional end (open end = until further notice), number of blocked instances (all or fewer), public reason.
- Blocked times are not bookings: no user, price, emails or usage.
- Blocked instances count against the instances of a resource. Booking, changing a booking and the free start times treat them like bookings. Nobody can book over a blocked time.
- Saving a blocked time lists the bookings it conflicts with. The user decides per booking to keep or cancel it. Nothing is shortened, split or cancelled automatically.
- Cancelled bookings get the cancellation email with the reason.
- New page `/blocked-times` with list, filter (resource, group, period), create, edit, end now, delete. New permission "Manage blocked times".
- Booking page shows the reason and period of blocked times of the selected resources.
- Event log entries for created, changed and deleted blocked times.
- Deleting a resource removes it from blocked times; blocked times without resources are deleted.

## Capabilities

### New Capabilities

- `blocked-times`: data, rules and conflict handling of blocked times, effect on bookings, events.
- `blocked-time-management-ui`: permission, navigation entry, list with filter, form, conflict dialog.

### Modified Capabilities

- `bookings`: the instance limit counts blocked instances; conflict message names the blocked time.
- `booking-ui`: blocked times of selected resources are shown on the booking page.
- `booking-emails`: the cancellation email names the blocked time when a booking is cancelled because of it.
- `resources`: deleting a resource also removes it from blocked times.

## Impact

- New `Slotter/BlockedTimes` (entity, service), EF Core migration, `BookingService` conflict and free-start queries, `BookingConflicts` input.
- New pages under `Components/Pages/BlockedTimes`, `AdminNavGroup`, `Permissions`, resx en/de, `EventTypes`.
- Docs: `docs/user-guide/blocked-times.md`, `docs/user-guide/bookings.md`, `docs/user-guide/roles.md` (permission), `zensical.toml`, README feature list.
- Out of scope: recurring blocked times (recurring closures belong to opening hours), blocking by schedule, a resource calendar view.
