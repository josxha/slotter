## Context

`BookingRules.Check` and `BookingSlots` read `Resource.SlotMinutes`, `EffectiveMinDurationMinutes` and `EndRule`. Option values (`ResourceOptionValue`) carry price, price mode and role access; they are the same on every resource that has the option. The booking page (`BookingWizard`) asks resource, duration, day, start time, then option values. #115 added `DurationField` and day slots anchored at midnight.

## Decisions

- **Settings on the value**: `ResourceOptionValue` gets nullable `SlotMinutes`, `MinDurationMinutes` and `EndRule`. Null means "as the resource". They are on the value, not on the assignment, like price and access: a value behaves the same on every resource.
  - Why not on the option: one option holds the different ways of use ("On site", "Lending"); the rules differ per value.
  - Why not on the assignment (per resource): the option form would not show the rules, and the same value could mean different things on two resources.
- **Value slot length = duration step, not start grid**: start and end stay on the resource grid (`IsOnSlotBoundary` with the resource's slot length); the duration must be a multiple of the value's slot length. A value slot length must be a multiple of the resource slot length, checked when a resource is saved and when an option of a resource is saved. Then `start + n × step` is always on the resource grid.
  - Why not a value grid anchored at midnight (as day slots of #115): a loan by the day would have to start at 00:00, so the opening hours would have to cover midnight. Pickup during opening hours would not be possible.
  - Why not a grid anchored at the start of the opening window: changes the slot boundary rule for all resources and stored bookings (same reason as in #115).
- **Effective rules**: one pure helper `EffectiveRules(resource, selectedValues)` returns grid (resource), duration step, minimum and end rule. `BookingRules.Check`, `BookingSlots` and the wizard use it. Only one assigned option per resource may contain values with booking rules (resource rule, like replacing prices), so at most one selected value sets them.
- **New violation** `DurationNotMultipleOfStep`, subject = value name. Reported only for a value with its own slot length; otherwise the existing slot boundary check covers the duration.
- **Booking page order**: after the resource the wizard shows the option with booking rules (if any) as its own step, then duration, day, start time, other options. Changing the value resets duration and later steps. A preselected interval (`/book?resource&start&end`) keeps resource and interval; after the value is chosen the wizard goes on as today: details if the interval fits, otherwise the start times of that day.
- **"Any" of a group**: the step is shown when all resources of the group have the same option with booking rules; the duration step is the value's slot length, the start grid the LCM of the resource grids (as today). Otherwise the wizard does not offer values with booking rules for "any"; a resource where that option is required is then never free for "any" (existing required-option check).
- **Duration in days**: the duration input shows days when the duration step is a multiple of 1440 minutes, otherwise hours as today.
- **Option form**: per value a `DurationField` for slot length and minimum duration (empty = as resource) and an end rule select with "as resource" as first entry.

## Risks / Trade-offs

- [Option shared by resources with different slot lengths] → saving the option or the resource is rejected with the resources that conflict.
- [Calendar drag selection does not know the value] → the calendar checks with the resource rules; the booking page asks the value and falls back to the start times if the interval does not fit.
- [Edit form for staff] → no new step; the rule check reports violations of the selected value.
