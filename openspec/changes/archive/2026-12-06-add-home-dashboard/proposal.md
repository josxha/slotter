## Why

The home page shows only a greeting. Users have no starting point: they look up their bookings, registrations and open events on three pages, and visitors do not see what Slotter offers before signing in.

## What Changes

- Signed-in users see buttons to book a resource (with "Book resources"), open the booking calendar and the events, and an agenda of the next 4 weeks grouped by day: own bookings, events they are registered for (highlighted) and events they may register for.
- Visitors who are not signed in see buttons "Book a resource" and "Register for an event", which lead to sign-in and then to the page, and the upcoming events open to all signed-in users.
- The announcements stay on the home page (see `announcements-ui`).

Out of scope: a month or week grid; the booking calendar covers it.

## Capabilities

### New Capabilities

- `home-page`: action buttons and agenda on the home page.

### Modified Capabilities

None.

## Impact

- `HomeAgenda` (grouping), `HomeService`; `EventRegistrationService.GetPublicUpcomingAsync`.
- `Home.razor`; resource strings (en, de).
- Docs: new `docs/features/home.md`, `docs/features/index.md`, `docs/index.md`, `README.md`.
