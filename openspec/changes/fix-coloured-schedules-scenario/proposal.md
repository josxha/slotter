## Why

The scenario "Two coloured schedules" expects the slot 12:00 to name "Lab". In the same scenario "Lab" opens at 12:30 and "Staff hours" is open until 12:30, so the slot 12:00 lies in "Staff hours". No implementation can meet the scenario as written, so it has no acceptance test.

## What Changes

- The scenario checks the slot 13:00, which lies in "Lab".

## Capabilities

### New Capabilities

None.

### Modified Capabilities

`booking-calendar`: scenario "Two coloured schedules" checks the slot 13:00. Requirement text unchanged.

## Impact

- Acceptance test for the scenario in `Slotter.AcceptanceTests`.
- No behavior change. `BookingCalendar.razor` gets `data-start` and `data-end` on open-time cells as a test hook (markup only).
