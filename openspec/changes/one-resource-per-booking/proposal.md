## Why

A booking can hold several resources for one interval (all or nothing, decision 023). Rules then have to combine resources (shortest slot length, longest cancellation deadline), one booking appears in several calendar rows, a deleted resource changes other users' bookings, and usage per resource has to be split from shared bookings (#78). Upcoming features (custom fields per resource, return form, payment status, buffer times) are simpler per resource.

## What Changes

- **BREAKING** A booking holds exactly one resource with its option values. Saving a booking with no or several resources is rejected.
- The booking page selects one resource or "any" of one group. Users who need several resources at the same time create one booking per resource; the all-or-nothing guarantee of decision 023 is dropped.
- Rules that combine resources are removed: shortest slot length for "start not in the past", longest cancellation deadline, one booking in several calendar rows, a booking losing one of its resources when a resource is deleted.
- Deleting a resource deletes its bookings; upcoming ones get the cancellation email.
- A migration splits existing bookings with several resources into one booking per resource (same user, booking user, interval, note, attributes, reminder, cancellation, history and stored prices per resource).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `bookings`: Booking data, Rules checked when booking, Start not in the past, Price of a booking, Bookings of deleted resources and options, Who may cancel, Change a booking, Booking history.
- `booking-ui`: Resource selection, Booking form fields, Live check and price, Booking details page, Start times, Any of a group, Resource choice, Blocked times on the booking page.
- `booking-calendar`: Bookings and blocked times in the grid.
- `booking-emails`: Booking confirmation.

## Impact

- Data model: the booking gets the resource, resource name, price per hour and option values; the booking item table is removed. EF Core migration with data split.
- `BookingService`, `BookingPolicy`, `BookingConflicts`, booking pages, calendar, emails, history, data cleanup, event bookings (already one resource), user deletion.
- Decision log: new entry superseding the "several resources" part of 023.
- Unit, integration and acceptance tests that use several resources per booking; `docs/features/` booking pages.
