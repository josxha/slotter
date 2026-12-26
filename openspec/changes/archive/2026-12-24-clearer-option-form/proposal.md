# Proposal

## Why

The option form shows every field of every value at once. With several values it is hard to see what a value changes compared to the resource, and a value that differs from another in one detail has to be entered from scratch (issue #174).

## What Changes

- Each value states per attribute whether it overrides the resource: price, slot length, minimum duration, end rule, and access ("Only for selected roles"). The inputs of an attribute are shown only while it is overridden.
- Only one value of the form is open at a time. The others show their name and a one-line summary of their overrides.
- Each value can be duplicated within the form; the copy comes directly after it.
- Values get a stored order that the form can change (move up/down, drag). The option list and the booking form show values in this order. Existing values keep their creation order.
- "Not overridden" maps to the existing defaults (price 0 added, empty booking rule, usable by all), so the overrides need no stored data.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `resource-options`: "Booking rules in the option form" no longer describes empty fields as "as the resource"; new requirement "Order of option values".
- `resource-management-ui`: new requirements for overrides in the option form, one open value at a time, duplicating a value and reordering values.

## Impact

- `Slotter/Components/Pages/Bookables/ResourceOptionEdit.razor` and a summary helper in `ResourceText`.
- `ResourceOptionValue.Position` with an EF Core migration (default 0; values are read by position, then id, so existing values keep their order without a data step); `ResourceOptionService`, `ResourceService` and the booking form order by it.
- Backup format version 5 with an upgrade step for `ResourceOptionValues.Position`.
- Resource strings (en, de).
- bUnit tests in `Slotter.Tests/Components/ResourceOptionPagesTests.cs`; acceptance step bindings for the new resource-management-ui scenarios.
- `docs/features/resource-options.md` and its screenshot.
