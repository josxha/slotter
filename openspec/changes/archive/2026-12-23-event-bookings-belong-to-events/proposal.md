## Why

Bookings of an event are stored as bookings of its responsible user. They show up in that user's "My bookings" and home page agenda, one per used resource, instead of the event. The bookings belong to the event, not to the person running it.

## What Changes

- Bookings of events are for no user. Lists and the details page show the event in place of the user.
- "My bookings" no longer lists bookings of events.
- Changing the responsible user no longer changes the event's bookings.
- The home page agenda lists each scheduled event the user is responsible for once, as that event, linking to the event page and marked as their responsibility. This also covers events without used resources, with registration off or restricted to roles, and events the user is also registered for.
- The responsible user may view the event page and open the event's bookings. The event page links the event's bookings for users who may open them.
- Access, self-booking and opening hours are still checked for the responsible user when the event is saved. The responsible user still gives the user feedback on event bookings.
- Existing event bookings lose their user (data migration).

## Capabilities

### New Capabilities

_None._

### Modified Capabilities

- `events`: used resources are bookings without a user; changing the responsible user does not touch them; deleted accounts.
- `bookings`: bookings of events are for no user; the responsible user may open them.
- `booking-ui`: event in place of the user; "My bookings" without event bookings.
- `booking-completion`: the responsible user gives the user feedback on event bookings.
- `data-cleanup`: anonymized event bookings keep no booking user (scenario reworded).
- `event-registration`: the responsible user may view the event.
- `event-registration-ui`: the event page links the event's bookings for users who may open them.
- `home-page`: the agenda lists events the user is responsible for instead of their bookings.

## Impact

- `Slotter/Bookings` (event booking sync, view and feedback rules, lists), `Slotter/Events` (view rule, responsible events query), `Slotter/Home`, `Home.razor`, booking pages.
- EF Core migration that clears the user of existing event bookings.
- Resources: new strings for the agenda item kind (en, de).
- Unit, bUnit and acceptance tests of the changed scenarios.
- Docs: `docs/features/home.md`, `docs/features/bookings.md`, `docs/features/events.md`.
