## Context

The resource form (`Slotter/Components/Pages/Bookables`) binds `CancellationDeadlineMinutes` to a numeric field. Options have their own form page with values, prices and access.

## Decisions

- **Deadline input**: a small component with a numeric field and a unit select, bound to minutes. Pure helpers `DeadlineUnit.Split(minutes)` (largest dividing unit) and `ToMinutes(value, unit)` are unit-tested. Empty number = no deadline, as today. Validation stays in the resource service (minutes range).
- **New option**: inline rows in the options section of the resource form (option name, value names as chips). The resource input carries the new options; the resource service validates them with the option rules and creates them with the resource changes in one transaction, then assigns them. A rejected option rejects the whole save, with the issue at the new option row.
- Why not the full option form: it holds values with price, price mode and role access; in a dialog over the resource form it is a second large form. The common case is a name and a few values; prices and access stay on the option page. Why not name only: an option needs at least one value (resource-options, "Option data").
- Alternative: save the option at once from a dialog → the option exists even if the resource form is abandoned.

## Risks / Trade-offs

- [Values with a price need a second step] → the saved resource form links the new option to its page.
