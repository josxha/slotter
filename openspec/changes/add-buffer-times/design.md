## Context

The instance limit counts overlapping bookings and blocked instances per moment (`BookingConflicts`, `CalendarLayout.IsFree`, `BookingSlots`). The rule check returns violations as problems; all of them reject.

## Decisions

- **Counting interval**: a booking counts on `[start − max(0, before − after), end + after)`. With constant buffers per resource this yields a gap of `max(before, after)` between consecutive bookings on one instance and keeps the existing sweep-line count unchanged. Alternative: separate buffer entries → stored data to keep in sync on every change (rejected by #51).
- **Calendar rows**: bookings are packed into rows by their counting interval, so a drawn buffer never covers another booking of its row.
- **Two checks**: the existing check on the plain interval (bookings and blocked times) runs first and always rejects. Then a buffer check on the counting intervals of bookings (`BookingConflicts.CheckBuffers`). Blocked instances count there with their plain interval clipped to the new booking: they take capacity, but a buffer may lie in a blocked time.
- **Warnings**: `BookingResult` and `BookingCheck` get a `Warnings` list beside `Problems`. A rule issue carries `Warning` when the booking user (`BookingParty`) may override it; buffer conflicts are warnings under the same condition. Save accepts warnings; the UI shows them in the details step and in the staff edit form.
- **Events**: event bookings have buffers towards other bookings. Saving an event does not check buffers; event managers plan the event times.
- **Calendar**: buffers are rendered as hatched segments next to the booking entry; free slots use the counting interval.
- **Permissions**: `IgnoreBufferTimes`, `IgnoreMinimumDuration` in category Bookings, in `Permissions.All` with resx keys.

## Risks / Trade-offs

- [A changed buffer makes existing bookings conflict] → existing bookings stay; only new bookings and changes of the interval or resource are checked (a change that keeps both skips the buffer check, as it skips blocked times).
