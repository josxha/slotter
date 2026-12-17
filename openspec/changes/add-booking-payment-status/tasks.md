## 1. Payment entity

- [ ] 1.1 `Payment` entity, migration of registration payment marks; verified by a migration test and the existing "Payment mark" scenarios
- [ ] 1.2 Booking payment service (mark paid/not paid, permission, history, event log); verified by bindings for the "Payment status" scenarios

## 2. Booking pages

- [ ] 2.1 Status in details and lists, buttons on the details page, filter in "All bookings", resx (en, de); verified by bindings for "Payment status on booking pages"
- [ ] 2.2 Update `docs/features/` booking pages

## Workflow follow-up

- Merge `one-resource-per-booking` first (both touch the booking model).
- Human review, then `openspec archive add-booking-payment-status` and spec links in `docs/` to `openspec/specs/`.
