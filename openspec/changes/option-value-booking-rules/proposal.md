## Why

Some resources are used in different ways that need different booking rules. A sewing machine is used on site by the hour, or lent out by the day and returned during a later opening window. Slot length, minimum duration and end rule belong to the resource, so both ways cannot be offered on one resource and one calendar (#138).

## What Changes

- An option value can set a slot length, a minimum duration and an end rule. While the value is selected, they replace those of the resource. Values without these settings use the rules of the resource.
- The value's slot length is the duration step: the duration is a multiple of it. Start and end stay on the slot grid of the resource, so a loan by the day can start at any start time of the resource (e.g. 14:00) and end 1, 2, … days later.
- The value's slot length must be a multiple of the slot length of every resource that has the option. A resource has at most one option with such values.
- The booking rule check reports "duration not a multiple of the slot length" for a value with its own slot length.
- Booking page: all options are asked directly after the resource, before the duration (today: after the start time). Since a booking has one resource (#118), they depend only on the chosen resource. Values with booking rules set the duration step, so they must come first; asking all options in one place keeps one step for options. The duration is entered in days when the step is a whole number of days.
- "Any" of a group: options that every resource of the group has are asked after the group; the other options of the chosen resource follow the resource choice. Values with booking rules are offered only for options every resource has.
- The option form takes slot length and minimum duration with a unit (as the resource form, see #115) and the end rule per value.
- Not part of this change: the price unit per hour or per day (#141). A lending value uses it to charge per day.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `resource-options`: new requirements "Booking rules of option values" and "Booking rules in the option form".
- `resources`: new requirements "Options with booking rules on a resource" and "Booking rules of the selected value"; "Booking rule check" gets the violation "duration not a multiple of the slot length".
- `booking-ui`: "Booking form fields" asks the options before the duration and uses the rules of the selected value; new requirements "Options after the resource", "Options for any of a group" and "Duration in days".

## Impact

- Option value entity and migration (three nullable columns), option rules, resource rules, `BookingRules`, free start times (`BookingSlots`), booking page (`BookingWizard`), option form, resx (en, de).
- Unit tests, bUnit tests, acceptance bindings for the new scenarios; `docs/features/` option and booking pages.
- Builds on #115 (duration with unit, day slots). Independent of the spec deltas of #141.
