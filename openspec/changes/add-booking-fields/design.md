## Context

Booking attributes come from configuration (`Bookings:Attributes`) and are stored per booking with label and value (`BookingAttributeValue`). Events have registration questions (`EventQuestion`) managed in the event form with the same types. After `one-resource-per-booking`, a booking has exactly one resource.

## Decisions

- **Definitions**: one entity `BookingField` with either `ResourceId` or `ResourceGroupId`, position, label, type, max length, choices, required, link, `Phase` (Booking, Completion) and `FilledBy` (User, Staff, Both). The editor component of event questions is generalized and reused in the resource and group forms. Alternative: separate tables for resource and group fields → duplicate code.
- **Values**: `BookingFieldValue` on the booking with label, type, value, `Phase` and `FieldId` (nullable, set null when the field is deleted). Validation reuses the attribute value rules.
- **Completion**: `CompletedAt`, `CompletedById` on the booking. "Complete" is a dialog on the details page for holders of the permission; user fields are an inline form for the booking's user. Event bookings are excluded (completion of events is the registration "completed" mark).
- **Permission**: `Permissions.CompleteBookings` in category Bookings.

## Risks / Trade-offs

- [Two kinds of booking questions (config attributes, resource fields)] → attributes stay for instance-wide questions (e.g. terms of use); docs explain when to use which.
