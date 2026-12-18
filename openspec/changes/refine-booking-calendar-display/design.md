## Context

`CalendarLayout.Range` spans the opening hours of any role and extends to every booking of the day. Rows are built per resource in `BookingCalendar.razor`; the first booking row gets the name, the free row "{name} ({n}×)" with n free instances. Entries carry `BookingId`, `EventId` or a blocked time; entry kinds are `Booking`, `OwnBooking` and `Blocked`. The group filter is a list of group ids in the URL (`group=`), passed to `BookingCalendarService`.

## Goals / Non-Goals

**Goals:** less closed space, one label per resource, highlight of related entries, complete legend, resource filter.

**Non-Goals:** changing which entries are shown, how rows are assigned or which slots are free.

## Decisions

- **Range**: `Range` extends only for bookings that do not overlap the opening-hours range (start ≥ latest closing or end ≤ earliest opening). Entries are already positioned by percentage; entries reaching beyond the range are clipped by the track (`overflow: hidden`) and keep their real times in the label. Alternative: never extend → a booking outside opening hours would be invisible.
- **Closed marking**: lighter hatch (design only, no spec text).
- **Row label**: computed in the component from `resource.Instances`; the free row gets no name. The `Calendar_FreeRow` resx key becomes `Calendar_ResourceInstances` ("{0} ({1}×)").
- **Highlight**: each entry gets `data-key` (`b{id}`, `e{id}`, `x{id}` for bookings, events, blocked times). The existing calendar JS module toggles a `cal-related` class on all entries with the same key on `pointerenter`/`focusin` and removes it on leave/blur. No server round trip. Alternative: Blazor `@onmouseover` → a render per mouse move over the circuit.
- **Event kind**: new `CalendarEntryKind.Event` for bookings of events, with its own CSS class. Blocked times of events stay `Blocked` (spec "Events in the grid").
- **Legend**: `CalendarLayout.EntryKinds(days)` returns the kinds present in the shown days, in fixed order; the component renders a sample with the entry class and the resx label (`Calendar_Legend_*`).
- **Resource filter**: `resource=` query parameter (repeatable, like `group=`). The service takes group ids and resource ids and shows the union. UI: a search field next to the group chips that lists resources the viewer sees; picked resources show as removable chips.

## Risks / Trade-offs

- [Cut entries hide their end visually] → the label and tooltip show the full period.
- [Hover has no effect on touch devices] → focus also highlights; details page lists the booking.
