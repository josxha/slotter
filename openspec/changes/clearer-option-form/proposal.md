# Proposal

## Why

The option form shows every field of every value at once. With several values it is hard to see what a value changes compared to the resource, and a value that differs from another in one detail has to be entered from scratch (issue #174).

## What Changes

- Each value states per attribute whether it overrides the resource: price, slot length, minimum duration, end rule, and access ("Only for selected roles"). The inputs of an attribute are shown only while it is overridden.
- Only one value of the form is open at a time. The others show their name and a one-line summary of their overrides.
- Each value can be duplicated within the form.
- No change to stored data: "not overridden" maps to the existing defaults (price 0 added, empty booking rule, usable by all).

Out of scope: changing the order of values (values have no stored order).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `resource-options`: "Booking rules in the option form" no longer describes empty fields as "as the resource"; the form refers to the overrides in resource-management-ui.
- `resource-management-ui`: new requirements for overrides in the option form, one open value at a time, and duplicating a value.

## Impact

- `Slotter/Components/Pages/Bookables/ResourceOptionEdit.razor` and a summary helper in `ResourceText`.
- Resource strings (en, de).
- bUnit tests in `Slotter.Tests/Components/ResourceOptionPagesTests.cs`; acceptance step bindings for the new resource-management-ui scenarios.
- `docs/features/resource-options.md` and its screenshot.
