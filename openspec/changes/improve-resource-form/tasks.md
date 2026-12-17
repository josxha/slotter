## 1. Cancellation deadline

- [ ] 1.1 `DeadlineUnit` helpers with unit tests (split 1440 → 1 day, 90 → 90 minutes, 120 → 2 hours, convert back)
- [ ] 1.2 Number + unit input in the resource form, resx (en, de); verified by bindings for the four "Cancellation deadline with unit" scenarios and the existing "Disable self-cancellation"

## 2. New option from the resource form

- [ ] 2.1 Extract the option form into a component; option page unchanged (existing option scenarios pass)
- [ ] 2.2 "New option" dialog in the resource form; verified by bindings for "Create an option while editing" and "Cancel the new option"

## 3. Docs

- [ ] 3.1 Update `docs/features/` resource page (deadline unit, new option)

## Workflow follow-up

- Human review, then `openspec archive improve-resource-form` and spec links in `docs/` to `openspec/specs/`.
- German term for options: rename in resx once decided (#45).
