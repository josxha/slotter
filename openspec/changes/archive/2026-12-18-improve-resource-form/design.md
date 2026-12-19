## Context

The resource form (`Slotter/Components/Pages/Bookables`) binds slot length, minimum duration, buffers and cancellation deadline (all minutes) to numeric fields. Options have their own form page with values, prices and access.

## Decisions

- **Duration input**: one reusable component `DurationField`, bound to minutes, used for all duration fields of the resource form. Pure helpers `TimeUnits.Split(minutes)` (largest dividing unit) and `ToMinutes(value, unit)` are unit-tested. Every field offers all three units: each maximum is at least 1 day. `DurationInput` keeps the entered unit while typing (60 entered as minutes stays 60 minutes). Empty number = null (no deadline, minimum duration one slot); required fields store 0 and the resource rules reject it, and the field stays empty instead of showing 0. An empty field starts in hours; the minimum duration starts in the unit of the slot length, so 45 with a 15-minute slot means 45 minutes. Error messages show durations with a unit. Validation stays in the resource rules (minutes).
- **Duration field layout**: number and unit select inside one underlined field, built on `MudInputControl` like `MudField`. The field label is linked to the number input (`ForId`); the unit select has no label, only `aria-label` "Unit"; helper and error text span the whole field. Tab moves from the number to the unit.
  - Compared by prototype: (A) `MudField` around a borderless number input and unit select; (B) numeric field and unit select side by side without gap, helper text rendered once below both. B does not look like one field: the select without label sits higher than the number, its underline and focus are separate, and the helper text needs own markup. A looks like one field, but `MudField` points its label at an internal id, so the label is not linked to the input. The chosen layout is A on `MudInputControl`, which sets the label target.
  - Why not an adornment: MudBlazor 9 inputs accept only adornment text or icons, no select.
- **Day slots**: the slot grid stays anchored at midnight (`BookingRules.IsOnSlotBoundary`), so a 1-day slot runs from 00:00 to 00:00 of the next day. A resource lent by the day needs a schedule open at midnight; with end rule "within opening hours" it must be open 00:00–24:00 on every day of the loan. The booking page, the calendar and the free-time search need no change: the start times of a day are one per slot, the calendar shows one slot per row only when the shown hours cover the whole day, and the grid of a group is the least common multiple of the slot lengths (30 and 1440 → 1440).
  - Why not a grid anchored at the opening time: changes the slot boundary rule for all resources and stored bookings.
- **New option**: inline rows in the options section of the resource form (option name, value names as chips). The resource input carries the new options; the resource service validates them with the option rules and creates them with the resource changes in one transaction, then assigns them. A rejected option rejects the whole save, with the issue at the new option row.
- Why not the full option form: it holds values with price, price mode and role access; in a dialog over the resource form it is a second large form. The common case is a name and a few values; prices and access stay on the option page. Why not name only: an option needs at least one value (resource-options, "Option data").
- Alternative: save the option at once from a dialog → the option exists even if the resource form is abandoned.

## Risks / Trade-offs

- [Values with a price need a second step] → the saved resource form links the new option to its page.
