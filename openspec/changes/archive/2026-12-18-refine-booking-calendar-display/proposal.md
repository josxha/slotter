## Why

The booking calendar uses much space for closed time, labels a resource with several instances on more than one row, explains only the schedule colours, and filters by group only. Users who care about one or two devices, or who want to see which entries belong to one booking, have to search the grid (#54, #80, #82).

## What Changes

- Shown hours follow the opening hours of any role. Bookings and blocked times that reach beyond them are cut at the edge; only a booking entirely outside them extends the range (#54).
- A resource with several instances is labelled once, on its top row, with the number of instances, e.g. "LS200 (4×)". The free row is no longer labelled with the free instances (#54). It is shown only while fewer rows than instances are in use, so a resource never has more rows than instances.
- Pointing at or focusing an entry highlights every entry of the same booking, event or blocked time in the shown days (#54).
- The legend also explains the kinds of entries in the shown days: "My booking", "Booked", "Event", "Blocked". Event entries get their own style (#82).
- The filter also accepts single resources. Groups and resources together show the union. Selected resources are part of the URL (`resource=3`) (#80).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `booking-calendar`: Shown time range, Compact rows for instances, Group filter and Day navigation (URL) change; new requirements for highlighting related entries and for the legend of entry kinds.

## Impact

- `CalendarLayout` (range, row labels), `BookingCalendarService` (resource filter), `BookingCalendar.razor` and its CSS/JS (labels, legend, hover), resx keys for the legend.
- Acceptance steps for "Compact rows for instances" and new scenarios.
- `docs/features/` calendar page and its screenshot.
