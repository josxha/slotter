## Why

Some devices need time before or after each booking for setup, cooling or cleaning. Rules like the minimum duration fit regular users, but staff sometimes need exceptions, e.g. a shorter internal booking of a machine with a 2-hour minimum (#51).

## What Changes

- A resource has a buffer before and a buffer after each booking (minutes, default 0). Consecutive bookings on one instance are at least the larger of the two buffers apart (no double counting). Buffers are not stored as entries.
- The booking page offers no start time whose booking would reach into a buffer; the calendar marks buffers.
- New permission "Ignore buffer times": holders book into buffers and only get a warning.
- New permission "Ignore minimum duration": holders book shorter than the minimum duration and only get a warning.

Depends on `one-resource-per-booking` (#78) for the booking model; merge that change first.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `resources`: new requirement "Buffer times".
- `bookings`: new requirements "Buffers between bookings" and "Override booking rules".
- `booking-calendar`: new requirement "Buffers in the grid".
- `booking-ui`: new requirement "Warnings for overridden rules".

## Impact

- Resource fields and form, conflict check and free-slot computation (booking page, calendar), rule check, two permissions with resx keys.
- `docs/features/` resource, booking and calendar pages; permission list.
