## Context

The resource form (`Slotter/Components/Pages/Bookables`) binds slot length, minimum duration, buffers and cancellation deadline (all minutes) to numeric fields. Options have their own form page with values, prices and access.

## Decisions

- **Duration input**: one reusable component `DurationField`, bound to minutes, used for all duration fields of the resource form. Pure helpers `TimeUnits.Split(minutes, units)` (largest dividing unit), `ToMinutes(value, unit)` and `UpTo(maxMinutes)` (units a field offers) are unit-tested. `DurationInput` keeps the entered unit while typing (60 entered as minutes stays 60 minutes). Empty number = null (no deadline, minimum duration one slot); required fields store 0 and the resource rules reject it. Validation stays in the resource rules (minutes).
- **Duration field layout**: number and unit select inside one underlined field, built on `MudInputControl` like `MudField`. The field label is linked to the number input (`ForId`); the unit select has no label, only `aria-label` "Unit"; helper and error text span the whole field. Tab moves from the number to the unit.
  - Compared by prototype: (A) `MudField` around a borderless number input and unit select; (B) numeric field and unit select side by side without gap, helper text rendered once below both. B does not look like one field: the select without label sits higher than the number, its underline and focus are separate, and the helper text needs own markup. A looks like one field, but `MudField` points its label at an internal id, so the label is not linked to the input. The chosen layout is A on `MudInputControl`, which sets the label target.
  - Why not an adornment: MudBlazor 9 inputs accept only adornment text or icons, no select.
- **New option**: inline rows in the options section of the resource form (option name, value names as chips). The resource input carries the new options; the resource service validates them with the option rules and creates them with the resource changes in one transaction, then assigns them. A rejected option rejects the whole save, with the issue at the new option row.
- Why not the full option form: it holds values with price, price mode and role access; in a dialog over the resource form it is a second large form. The common case is a name and a few values; prices and access stay on the option page. Why not name only: an option needs at least one value (resource-options, "Option data").
- Alternative: save the option at once from a dialog → the option exists even if the resource form is abandoned.

## Risks / Trade-offs

- [Values with a price need a second step] → the saved resource form links the new option to its page.
