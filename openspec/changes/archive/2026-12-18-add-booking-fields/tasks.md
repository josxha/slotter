## 1. Fields when booking

- [x] 1.1 `BookingField` and `BookingFieldValue` entities and migration; verified by service tests
- [x] 1.2 Field editor in resource and group forms (generalized from event questions); verified by the "Add a field to a resource" scenario
- [x] 1.3 Booking page, edit form, details, history, confirmation email; verified by bindings for the booking-fields scenarios

## 2. Completion

- [x] 2.1 Permission "Complete bookings" (resx en, de), feedback fields (checklist type, separate answers for "both", one shared answer for "either") and completion service with unit/integration tests (before end, required, cancelled, event booking, checklist, both sides, either side)
- [x] 2.2 Details page: "Complete" dialog and user feedback form; event type "booking completed"; verified by bindings for the booking-completion scenarios and bUnit page tests

## 3. Docs

- [x] 3.1 `docs/features/` booking and resource pages, permission list; README feature list

## Workflow follow-up

- Merge `one-resource-per-booking` first.
- Human review, then `openspec archive add-booking-fields` and spec links in `docs/` to `openspec/specs/`.
