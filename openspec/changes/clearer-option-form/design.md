# Design

## Context

`ResourceOptionEdit.razor` renders each value as a grid of all inputs. Values are stored ordered by id; a new value is saved after the existing ones. The stored model already expresses "not overridden": price 0 with mode "adds", null booking rules, `UsableByAll = true`.

## Goals / Non-Goals

**Goals:** form-only change, no migration, no service change.

**Non-Goals:** reordering values; changing the option list beyond what it shows today.

## Decisions

- **Override state lives in the row, not in the entity.** `ValueRow` gets flags `OverridesPrice`, `OverridesSlot`, `OverridesMinDuration`, `OverridesEndRule`, initialised from the value (price ≠ 0 or mode `Replaces`; field not null). Access uses the existing `UsableByAll` inverted. On save, a row with a flag off writes the default into the entity (price 0, `Adds`, `PerHour`; null rule; `UsableByAll = true`, roles cleared). While the form is open, turning a flag off keeps the entered value in the row so turning it on again restores it.
  - Alternative: clear the field immediately when switched off. Rejected: losing input on an accidental click.
- **Components:** `MudSwitch` per override; `MudExpansionPanels` with `MultiExpansion="false"` for the values. The panel header shows the name (or a placeholder for an empty name), the summary when closed, an error icon when the row has errors, and the duplicate and delete buttons.
  - The expanded row is tracked by the component (index), not by MudBlazor's internal state, so "open the new value" and "open the first value with an error" are set from code.
- **Summary text:** a helper `ResourceText.ValueSummary(value, overrides, roles, L, currency)` joins the price with unit and mode (e.g. "+€2.00 / hour", "€5.00 / day (replaces)"), slot length, minimum duration, end rule and role names with " · "; "As the resource" if nothing is overridden. Reuses the price and duration formatting of the option list.
- **Duplicate:** copies the row's value and flags and the role ids, name via `CopyName.Of(name, L["Common_CopyName"], ResourceOptionValue.NameMaxLength)`. The copy is appended at the end, because values are stored and loaded by id; inserting below the source would move it after saving.
- **Errors:** after a rejected save, open the lowest index with an issue whose field starts with `ResourceFields.Value(i)`.

## Risks / Trade-offs

- [Existing acceptance bindings and bUnit tests fill fields that are now hidden] → helpers turn the matching override on before filling; adjust in the same change.
- [Price unit of a non-overriding value is reset to "per hour"] → no effect, the price is 0.
