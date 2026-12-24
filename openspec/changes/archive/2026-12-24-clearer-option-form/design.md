# Design

## Context

`ResourceOptionEdit.razor` renders each value as a grid of all inputs. Values have no stored order; services sort them by id. The stored model already expresses "not overridden": price 0 with mode "adds", null booking rules, `UsableByAll = true`.

## Goals / Non-Goals

**Goals:** overrides without new columns; one new column for the order.

**Non-Goals:** changing what the option list shows beyond the order.

## Decisions

- **Override state lives in the row, not in the entity.** `OptionValueRow` gets flags `OverridesPrice`, `OverridesSlot`, `OverridesMinDuration`, `OverridesEndRule`, initialised from the value (price ≠ 0 or mode `Replaces`; field not null). Access uses the existing `UsableByAll` inverted. On save, a row with a flag off writes the default into the entity (price 0, `Adds`, `PriceUnit.Hour`; null rule; `UsableByAll = true`, roles cleared). While the form is open, turning a flag off keeps the entered value in the row so turning it on again restores it. An override that is on but stores the default (empty slot length or minimum duration, price 0 adding) is saved as is and opens as off: it has the same effect as no override, as before this change.
  - Alternative: clear the field immediately when switched off. Rejected: losing input on an accidental click.
- **Components:** `MudSwitch` per override. Each value is an `OptionValuePanel` (header with name, summary when closed, error icon, move, duplicate and delete buttons; inputs when open) inside a `MudDropContainer` with one reorderable `MudDropZone`. The drop zone does not re-render its items when the form renders, so the panel is its own component (input changes re-render it) and the form calls `Refresh()` after changing the rows.
  - Alternative: `MudExpansionPanels`. Rejected: its panels cannot be dragged inside a drop zone.
  - The open value cannot be dragged (`ItemDisabled`), so selecting text in its inputs does not start a drag.
  - Only the drag handle of a closed value starts a drag (`MudDragHandle`), so touch scrolling and taps on its buttons do not move it. A drop at the own place changes nothing.
  - `OptionValueRows` keeps the rows, their order and the open row; it is plain C# and unit-tested.
- **Summary text:** a helper `ResourceText.ValueSummary(row, roleNames, currency, L)` joins the price with unit and mode (e.g. "+€2.00 / hour", "€5.00 / day instead of the resource price"), slot length, minimum duration, end rule and role names with " · "; "As the resource" if nothing is overridden. Reuses the price and duration formatting of the option list.
- **Order:** new column `ResourceOptionValue.Position` (int, default 0). Saving writes 0..n-1 from the form order. All reads order by `(Position, Id)`: `ResourceOptionService` (form and list), `ResourceService` (booking options), `CopyAsNew` keeps positions. Existing rows all get 0, so `(Position, Id)` keeps their creation order without a data step in the migration.
  - Alternative: fill positions in the migration. Rejected: needs hand-written SQL; the tie-break by id gives the same order.
- **Reorder UI:** dragging plus up/down buttons in each panel header, so reordering also works by keyboard and on touch screens.
- **Backups:** `ResourceOptionValues` gains a column, so `BackupFormat.CurrentVersion` becomes 5 with an upgrade step that sets `Position` to 0 for version-4 rows. The column snapshot test enforces this. PR 176 (event templates) also plans format 5 and a migration: whichever merges second moves its migration and format version after the other.
- **Duplicate:** copies the row's value and flags and the role ids, name via `CopyName.Of(name, L["Common_CopyName"], ResourceOptionValue.NameMaxLength)`, inserted directly after the source.
- **Errors:** after a rejected save, open the lowest index with an issue whose field starts with `ResourceFields.Value(i)`.

## Risks / Trade-offs

- [Existing acceptance bindings and bUnit tests fill fields that are now hidden] → helpers turn the matching override on before filling; adjust in the same change.
- [Price unit of a non-overriding value is reset to "per hour"] → no effect, the price is 0.
