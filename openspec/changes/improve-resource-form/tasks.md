## 1. Durations with unit

- [x] 1.1 `TimeUnit` helpers with unit tests (split 1440 → 1 day, 90 → 90 minutes, 120 → 2 hours, only offered units, convert back)
- [x] 1.2 `DurationField` (number + unit in one field) for slot length, minimum duration, buffers and cancellation deadline in the resource form, resx (en, de); bUnit tests; verified by bindings for the "Durations with unit" scenarios, "Validation error" and "Disable self-cancellation"

## 2. Day slots

- [x] 2.1 Slot length up to 1440 minutes (`Resource.MaxSlotMinutes`), error text (en, de); unit tests for day slots: rules, free start times, group grid, buffers, calendar slots and selection; bUnit test for the booking page; verified by bindings for "Slot length of one day", "Lent by the day" and "Day slots start at midnight"

## 3. New option from the resource form

- [x] 3.1 Resource input with new options; resource service validates them with the option rules and creates and assigns them in the save transaction; unit tests (created and assigned, duplicate name rejects the whole save, no value rejected)
- [x] 3.2 Inline "New option" rows in the resource form (name, value chips), issues at the row, resx (en, de); verified by bindings for "Create an option while editing", "Leave without saving" and "Option name already used"

## 4. Docs

- [x] 4.1 Update `docs/features/` resource page (duration units, day slots, new option)

## Workflow follow-up

- Human review, then `openspec archive improve-resource-form` and spec links in `docs/` to `openspec/specs/`.
- German term for options: rename in resx once decided (#45).
