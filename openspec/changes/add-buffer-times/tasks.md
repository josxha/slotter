## 1. Buffers

- [ ] 1.1 Buffer fields on resources, form fields, validation on the slot grid, migration; verified by "Buffer not on the slot grid"
- [ ] 1.2 Counting interval in conflict check, free slots and calendar with unit tests (gap, no double counting, instances); verified by bindings for "Buffers between bookings"
- [ ] 1.3 Calendar buffer marks; verified by "Buffer after a booking"

## 2. Override permissions

- [ ] 2.1 Permissions with resx (en, de); problem severity and warnings in the rule check; verified by bindings for "Override booking rules"
- [ ] 2.2 Booking page offers overridden times and shows warnings; verified by "Duration below the minimum"

## 3. Docs

- [ ] 3.1 `docs/features/` resource, booking and calendar pages; permission list

## Workflow follow-up

- Merge `one-resource-per-booking` first.
- Human review, then `openspec archive add-buffer-times` and spec links in `docs/` to `openspec/specs/`.
