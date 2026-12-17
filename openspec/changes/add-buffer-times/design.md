## Context

The instance limit counts overlapping bookings and blocked instances per moment (`BookingConflicts`, `CalendarLayout.IsFree`, `BookingSlots`). The rule check returns violations as problems; all of them reject.

## Decisions

- **Counting interval**: a booking counts on `[start − max(0, before − after), end + after)`. With constant buffers per resource this yields a gap of `max(before, after)` between consecutive bookings on one instance and keeps the existing sweep-line count unchanged. Alternative: separate buffer entries → stored data to keep in sync on every change (rejected by #51).
- **Warnings**: problems get a severity; `BookingPolicy` lowers buffer and minimum-duration problems to warnings when the booking user holds the matching permission. Save accepts warnings; the UI shows them in the details step and in the staff edit form.
- **Calendar**: buffers are rendered as hatched segments next to the booking entry; free slots use the counting interval.
- **Permissions**: `IgnoreBufferTimes`, `IgnoreMinimumDuration` in category Bookings, in `Permissions.All` with resx keys.

## Risks / Trade-offs

- [A changed buffer makes existing bookings conflict] → existing bookings stay; only new bookings and changes are checked.
