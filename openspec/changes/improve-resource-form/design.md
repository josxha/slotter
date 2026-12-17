## Context

The resource form (`Slotter/Components/Pages/Bookables`) binds `CancellationDeadlineMinutes` to a numeric field. Options have their own form page with values, prices and access.

## Decisions

- **Deadline input**: a small component with a numeric field and a unit select, bound to minutes. Pure helpers `DeadlineUnit.Split(minutes)` (largest dividing unit) and `ToMinutes(value, unit)` are unit-tested. Empty number = no deadline, as today. Validation stays in the resource service (minutes range).
- **New option**: the option form body is extracted into a component used by the option page and by a `MudDialog` opened from the resource form. The dialog saves the option through the existing option service and returns its id; the resource form adds it to its in-memory assignments. Alternative: navigate to the option page with a return URL → loses unsaved resource data or needs state storage.

## Risks / Trade-offs

- [Option saved but resource form abandoned] → the option exists unassigned, like an option created on its own page.
