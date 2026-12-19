## 1. Data and rules

- [x] 1.1 `ResourceOptionValue.SlotMinutes`, `MinDurationMinutes`, `EndRule` (nullable) and migration; option rules (slot length 5–1440 dividing 1440, minimum a multiple of the value's slot length); verified by unit tests in `CatalogRulesTests` and the bindings for "Invalid value slot length" and "Value minimum not a multiple"
- [x] 1.2 Resource rules: at most one option with booking rules, value slot length a multiple of the resource slot length (on resource save and option save); verified by unit tests and the bindings for "Two options with booking rules" and "Value slot length not a multiple of the resource slot length"
- [x] 1.3 `BookingRules.Effective` and `BookingRules.Check` with `DurationNotMultipleOfStep`; verified by unit tests in `BookingRulesTests` and the bindings for the scenarios of "Booking rules of the selected value" and "Lending of 30 hours"

## 2. Booking page

- [x] 2.1 `BookingSlots` uses the effective rules (duration step, minimum, end rule); verified by unit tests in `BookingSlotsTests`
- [x] 2.2 Wizard: options step after the resource (shared options for "any" of a group, remaining options after the resource choice), duration in days, preselected interval; resx (en, de); verified by bUnit tests in `BookingWizardTests`, the bindings for the scenarios of "Options after the resource", "Options for any of a group" and "Duration in days", and the reworded binding of "Required option"

## 3. Option form

- [x] 3.1 Slot length, minimum duration and end rule per value in the option form, list shows them; resx (en, de); verified by bUnit tests in `ResourceOptionPagesTests` and the bindings for "Lending value" and "Booking rules in the list"

## 4. Docs

- [x] 4.1 Update `docs/features/` option and booking pages
