# Proposal

## Why

The booking page is one form: users pick resources from a dropdown, enter date, start and end, and learn from the live check whether the time is free. Finding a free time takes trial and error. Appointment tools such as cal.com let users pick a duration and then show only free days and start times.

## What Changes

- **Step-by-step booking page** `/book` instead of the form:
  1. **Resources**: all resources the user may book, as selectable chips; groups as filter chips above them.
  2. **Duration** in hours, on the common slot grid, at least the longest minimum duration.
  3. **Month calendar**: days with at least one free start time are selectable; other days are disabled.
  4. **Start times** of the selected day as buttons "13:00–15:00"; the end is start plus duration.
  5. **Details**: option values per resource, note, booking attributes, reminder, price; then "Book".
- A start time is offered only if the booking passes every rule (opening hours of the user, end rule, minimum duration, start not in the past) and the conflict check for all selected resources.
- Changing an earlier step keeps later choices where still valid and clears them otherwise.
- Staff keep the current form for changing bookings (exact start and end, extending a running booking).
- Out of scope: multi-week calendars, showing booked times of others, time zone choice per user.

## Capabilities

### New Capabilities

### Modified Capabilities
- `booking-ui`: Resource selection, form fields and live check of the booking page replaced by steps; the edit form stays for staff.

## Impact

- New pure `BookingSlots` (free start times per day) using `BookingRules` and `BookingConflicts`; `BookingService.GetFreeStartsAsync`.
- `Book.razor` with new step components; `BookingForm.razor` stays for `/bookings/{id}/edit`.
- resx en/de; user guide bookings.
