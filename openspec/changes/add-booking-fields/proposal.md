## Why

Booking attributes are defined once in configuration and apply to every booking. Some resources need their own questions, e.g. material, purpose or cost centre (#47). Lending devices needs a return form on completion that records completeness, missing parts and defects (#46). Events already have per-event registration questions managed in the UI.

## What Changes

- Resources and resource groups get booking fields, managed in their forms like event registration questions: label, type (`text`, `checkbox`, `select`), required, link, and a phase: asked **when booking** or **on completion** (#47, #46).
- Fields asked when booking are shown and validated on the booking page and in the staff edit form; values are stored with label and kept when a field changes or is removed (#47).
- A booking can be completed from its end on. Completion fields say who fills them: the user the booking is for, holders of the new permission "Complete bookings", or both. Holders of "Complete bookings" complete the booking; the user the booking is for fills their fields from the details page (#46).
- Booking details and history show field values and the completion.

Depends on `one-resource-per-booking` (#78): fields belong to the one resource of a booking. Merge that change first.

## Capabilities

### New Capabilities

- `booking-fields`: per-resource and per-group fields asked when booking, their values and storage.
- `booking-completion`: completing a booking, completion fields, who fills them, permission "Complete bookings".

### Modified Capabilities

- `resource-management-ui`: new requirement "Booking fields in resource and group forms".

## Impact

- New entities for field definitions (resource or group) and values on bookings; migration.
- Resource and group forms, booking page, edit form, details page, history, emails (confirmation lists booking-phase values).
- New permission with resx keys; event types for completion.
- `docs/features/` booking and resource pages.
