## Why

A user responsible for an event sees its bookings in the home page agenda, one per used resource, instead of the event. The agenda should show the event they run, so they recognise their upcoming events.

## What Changes

- The agenda lists each scheduled event the user is responsible for once, as that event, linking to the event page and marked as their responsibility.
- Bookings that belong to an event are no longer listed as agenda items.
- Events the user is responsible for are listed even if they use no resources, have registration off or are restricted to roles.
- An event the user is responsible for and registered for is listed once, as responsible.
- The responsible user may view the event page, so the agenda link always opens.

## Capabilities

### New Capabilities

_None._

### Modified Capabilities

- `home-page`: the agenda lists events the user is responsible for instead of their bookings; event bookings are not listed.
- `event-registration`: the responsible user may view the event.

## Impact

- `Slotter/Home` (agenda items, new item kind), `Slotter/Components/Pages/Home.razor`, `Slotter/Events/EventRegistrationRules.cs` and the queries that check who may view an event.
- Resources: new strings for the item kind (en, de).
- Tests: `HomeServiceTests`, `EventRegistrationRulesTests`, acceptance step for "Responsible for an event".
- Docs: `docs/features/home.md`.
