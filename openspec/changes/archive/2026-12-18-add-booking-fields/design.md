## Context

Booking attributes come from configuration (`Bookings:Attributes`) and are stored per booking with label and value (`BookingAttributeValue`). Events have registration questions (`EventQuestion`) managed in the event form with the same types. After `one-resource-per-booking`, a booking has exactly one resource.

## Decisions

- **Definitions**: one entity `BookingField` with either `ResourceId` or `ResourceGroupId`, position, label, type, max length, choices, required, link, `Phase` (Booking, Feedback), `FilledBy` (User, Staff, Both, Either) and, for `checklist`, the items (stored like select choices). The editor component of event questions is generalized and reused in the resource and group forms. Alternative: separate tables for resource and group fields → duplicate code.
- **Values**: `BookingFieldValue` on the booking with label, type, value, `Phase`, `GivenBy` (User, Staff) and `FieldId` (nullable, set null when the field is deleted). A "both" field has up to two rows, one per side, so neither answer overwrites the other. An "either" field has at most one row; `GivenBy` and `GivenById` name who gave its current value, and a changed answer of either side updates that row. Its required flag applies at completion only, so the user may leave it to staff. Whether a row is shared follows the field's current "given by", so a later change of the definition applies to answers given before. The completion sends the values staff were shown; a shared answer they kept as shown stays as stored, with its giver, even if the user changed it meanwhile, and the history lists only what staff gave or changed. An unchecked checkbox or checklist of the user is no answer while none is stored. A checklist value stores the checked items (JSON array) plus the item list at answering time. Validation reuses the attribute value rules.
- **Completion**: `CompletedAt`, `CompletedById` on the booking. "Complete" is a dialog on the details page for holders of the permission; user feedback is an inline form for the booking's user. Event bookings are included: their user is the responsible user. This is separate from the "completed" mark of event registrations, which concerns participants.
- **Permission**: `Permissions.CompleteBookings` in category Bookings.

## Risks / Trade-offs

- [Two kinds of booking questions (config attributes, resource fields)] → attributes stay for instance-wide questions (e.g. terms of use); docs explain when to use which.
