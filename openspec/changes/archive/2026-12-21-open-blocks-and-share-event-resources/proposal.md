## Why

Staff who see a block in the calendar cannot open it there; they have to find it in the block list. An event cannot use some instances of a resource and block others at the same time, e.g. use one printer for a workshop and keep a second one free of bookings as a spare.

## What Changes

- Holders of "Manage blocks" open a block that belongs to no event from the calendar in the block form. Others see the block as today, without a link. Blocks of events keep opening the event page.
- An event may use and block the same resource. Each part has its own number of instances; together they stay within the instances of the resource. "All" in one part excludes the other part.
- The event form lets a resource be selected in "Uses" and "Blocks" at once.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `booking-calendar`: "Bookings and blocks in the grid" adds who opens a block.
- `events`: "Used and blocked resources" allows a resource to be used and blocked, with the instance rule for both parts.
- `event-management-ui`: "Event form" drops "each resource in one of them" and states the rule for a resource in both selections.

## Impact

- `BookingCalendar.razor`: link blocks (not of events) to `/blocks/{id}` for holders of "Manage blocks"; the calendar entry needs the block id.
- `EventResource`: key becomes event, resource and mode; EF Core migration (existing rows keep their single mode).
- `EventService`: validation of duplicates per mode and of the instance sum; bookings and the block of an event are already built per mode.
- `EventEdit.razor`: a resource may appear in both selections; instances per selection.
- Acceptance tests: bind the new scenarios, update `covered-scenarios.txt`.
- Docs: `docs/features/booking-calendar.md`, `docs/features/events.md`.
