# Proposal

## Why

Resources can be booked any time into the future. Operators cannot stop users from reserving slots months ahead, which blocks resources for others and makes planning harder (issue #201).

## What Changes

- A resource group gets an optional booking horizon: how far ahead its resources can be booked (a duration, 1 minute to 365 days). Empty means no limit, the default.
- A resource inherits the group's horizon and can override it ("Overrides booking horizon"), like the other group defaults.
- A booking whose start lies later than now plus the horizon is rejected with a message that names the latest possible start. The start counts, not the end, so long bookings that start in time may end later.
- New permission "Ignore booking horizon" (category "Bookings"): for its holders a booking beyond the horizon is only a warning, as with "Ignore buffer times". Holding "Book for others" alone does not lift the horizon.
- A staff change keeps an unchanged start that lies beyond the horizon (e.g. after the horizon was shortened).
- The booking page does not offer start times beyond the horizon; the calendar does not let a selection start in such slots.
- Not affected: bookings of events and blocks.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `resource-groups`: group booking defaults include the optional booking horizon.
- `resources`: horizon as setting with override.
- `bookings`: horizon rule when booking and changing; "Ignore booking horizon" permission.
- `resource-management-ui`: horizon in group and resource form, with override switch and duration unit.
- `booking-ui`: start times limited by the horizon; warning for holders of the ignore permission.
- `booking-calendar`: a selection cannot start beyond the horizon.

## Impact

- `BookingSettings`, `ResourceOverrides`, resource and group forms, `ResourceRules`/`BookingPolicy`, `BookingService`, booking wizard and calendar selection.
- Migration (new nullable column on group defaults and resource own settings), backup format +1.
- Permission catalog, resx (en, de), docs (resources and booking feature pages).
- Overlaps with the open change for resource sets (members of a set have no settings of their own); whichever merges later adapts.
