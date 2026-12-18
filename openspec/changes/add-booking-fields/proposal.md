## Why

Booking attributes are defined once in configuration and apply to every booking. Some resources need their own questions, e.g. material, purpose or cost centre (#47). Lending devices and using machines needs feedback on the state of the resource after use: completeness, missing parts, defects (#46). Events already have per-event registration questions managed in the UI.

## What Changes

- Resources and resource groups get booking fields, managed in their forms like event registration questions: label, type (`text`, `checkbox`, `select`, and `checklist` for feedback), required, link, and a phase: asked **when booking** or as **feedback** after the booking (#47, #46).
- Fields asked when booking are shown and validated on the booking page and in the staff edit form; values are stored with label and kept when a field changes or is removed (#47).
- Feedback describes the state of the resource after use: free text or structured, e.g. a checklist of the parts of a lent device. Each feedback field says who gives it: the user the booking is for, holders of the new permission "Complete bookings", or both; with "both" each side gives its own answer (#46).
- From its end on, holders of "Complete bookings" complete a booking with their feedback; the user gives theirs on the details page. Bookings of events take feedback too; their user is the event's responsible user (#46).
- Booking details and history show field values and the completion.

Depends on `one-resource-per-booking` (#78): fields belong to the one resource of a booking. Merge that change first.

## Capabilities

### New Capabilities

- `booking-fields`: per-resource and per-group fields asked when booking, their values and storage.
- `booking-completion`: feedback after a booking (who gives it, separate answers, checklists), completing a booking, permission "Complete bookings".

### Modified Capabilities

- `resource-management-ui`: new requirement "Booking fields in resource and group forms".
- `booking-ui`: new requirement "Completion and feedback on the details page".

## Impact

- New entities for field definitions (resource or group) and values on bookings; migration.
- Resource and group forms, booking page, edit form, details page, history, emails (confirmation lists booking-phase values).
- New permission with resx keys; event types for completion.
- `docs/features/` booking and resource pages.
