## 1. Cancellation deadline

- [x] 1.1 `DeadlineUnit` helpers with unit tests (split 1440 → 1 day, 90 → 90 minutes, 120 → 2 hours, convert back)
- [x] 1.2 Number + unit input in the resource form, resx (en, de); verified by bindings for the four "Cancellation deadline with unit" scenarios and the existing "Disable self-cancellation"

## 2. New option from the resource form

- [x] 2.1 Resource input with new options; resource service validates them with the option rules and creates and assigns them in the save transaction; unit tests (created and assigned, duplicate name rejects the whole save, no value rejected)
- [x] 2.2 Inline "New option" rows in the resource form (name, value chips), issues at the row, resx (en, de); verified by bindings for "Create an option while editing", "Leave without saving" and "Option name already used"

## 3. Docs

- [x] 3.1 Update `docs/features/` resource page (deadline unit, new option)

## Workflow follow-up

- Human review, then `openspec archive improve-resource-form` and spec links in `docs/` to `openspec/specs/`.
- German term for options: rename in resx once decided (#45).
