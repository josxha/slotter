## Context

Bookings (`Booking`, `BookingItem`) and blocked times (`BlockedTime`, `BlockedTimeResource`) already exist. `BookingService.SlotResourceAsync` loads a resource with its applicable schedules (`BookingRules.ApplicableScheduleIds`) and booked intervals for one party; `OpeningHoursCalculator.GetDay` gives the windows of a schedule on a date. Visibility of booking details is `BookingActor.MayViewAll` ("View bookings" or administrator) or own booking (`MaySee`). The booking page already has group filter chips.

## Goals / Non-Goals

**Goals:**
- Show the occupancy of all resources for one day without exposing personal data to users without "View bookings".
- Reuse the existing visibility and opening-hours logic.

**Non-Goals:**
- Week or month views, moving bookings by drag and drop, anonymous access, booking for others from the grid.

## Decisions

### D1 Own component instead of a scheduler library
The grid is a Razor component: one CSS grid row per lane, entries positioned by percentage of the shown time range. MudBlazor has no resource timeline; scheduler packages (e.g. Radzen, Syncfusion) add a second UI framework or a commercial license for a single view.
- Alternative: FullCalendar via JS interop. Rejected: resource timeline is a premium plugin.

### D2 Data shape without personal data by default
`BookingCalendarService.GetDayAsync(actor, date, groupIds)` returns `CalendarDay(Date, From, To, Resources)`; a resource has `CanBook`, closed periods, rows of entries, the free row count and free-slot flags; an entry has start, end, kind (`Booking`, `OwnBooking`, `Blocked`), booking id only for own bookings or when `MayViewAll`, user name only when `MayViewAll`, reason for blocked times. Data for other users' bookings is never loaded into the entry, so the component cannot render it by mistake. Tested at service level.

### D3 Compact rows
`CalendarLayout.Assign(entries)`: entries sorted by start, then longer first; each goes to the first row whose last entry ended at or before its start, else a new row. This greedy interval partitioning uses the minimum number of rows (= largest overlap). A blocked time with k blocked instances is expanded to k entries. For resources with more than one instance a free row follows; its count n = instances − rows (floored at 0) is the number of instances unused all day. Free-slot flags are per resource (capacity), not per row, so every row of a bookable resource accepts a selection. Pure static code in `CalendarLayout` (also range, closed periods, slots and selection), unit-tested.

### D4 Shown time range
Range = earliest opening to latest closing on that date over the applicable schedules of the viewer for the shown resources, extended to cover bookings of that day, rounded to full hours. If no resource opens and no booking exists, the page shows "No resource is open on this day." Blocked times are clipped to the range. Closed periods per row are the gaps between the union of the viewer's applicable windows for that resource.

### D5 Resources shown
All resources, sorted by group (no group last) then name, including resources the viewer may not book: occupancy is the purpose. `CanBook` (same rule as `GetBookableResourcesAsync` for oneself) only controls the link to `/book?resource={id}`.

### D6 URL state
`/calendar?date=yyyy-MM-dd&group=1&group=2`. Navigation updates the URL with `NavigateTo(replace: true)`, so links can be shared and the browser back button leaves the page.

### D7 Labels
Own booking: "My booking". Other booking without "View bookings": "Booked". With "View bookings": full name of the user the booking is for, else user name, "Deleted user" when the account is gone. Blocked: "Blocked: {reason}", "1 of 2 instances" for partial blocks in the tooltip. Times in the tooltip use `BookingFormat`.

### D8 Selecting a time
Each bookable resource gets per slot a free flag (open for the viewer, not ended, fewer overlapping entries than instances), computed in `GetDayAsync` on the resource's slot grid with the existing `BookingConflicts` and opening-hours logic. Pointer events (mouse, touch, pen) are handled in a small JS module `BookingCalendar.razor.js` (collocated with the component) that highlights cells and calls back to .NET only on release with the start and end slot; the selection grows from the start slot over contiguous free slots and is extended to the minimum duration, which must also be free (`CalendarLayout.Selection`, mirrored in the highlight). The slot flags use the union of the viewer's windows and ignore the end rule, so on release the page checks the interval with `BookingService.GetFreeResourcesAsync` (same rule as the booking page) and shows a message if it fails. Slots after closing are never selectable, also for resources whose end may exceed closing. Entries stay hit-testable for their tooltips; the module finds the slot below with `elementsFromPoint`. Listeners are registered per component instance, so a grid that disappears and returns does not leak window listeners. Blazor events alone would send one round trip per pointer move.
The URL uses local ISO times; `BookingWizard` reads `start`/`end`, sets duration, day and start, and runs the same free-start check as a manual choice, so a stale link falls back to the day's start times.
- Alternative: open a dialog in the calendar. Rejected: the wizard already holds option, attribute and price steps.

## Risks / Trade-offs

- [Many resources] → one query for bookings and one for blocked times of the day across all shown resources; schedules come from the catalog cache.
- [Narrow screens] → the grid scrolls horizontally with a sticky resource column.
- [Selection on touch screens conflicts with scrolling] → selection starts only after a short press on touch; plain swipes scroll.
- [Row is not a physical instance] → rows are a layout only; docs say so.

## Migration Plan

None (no schema change).

### D9 Week view
The week view stacks one day grid per shown day instead of putting days side by side, so rows, compact instances and selection work as in the day view and the page stays readable on narrow screens. Days and hours come from the opening hours of any role (default schedule and all role schedules of the shown resources), so members also see days and hours that only other roles may book, shaded as closed. All days of the week share the earliest start and latest end, so the grids line up. The week starts on the first day of the week of the UI language. `GetDayAsync` and `GetWeekAsync` share one loader that reads resources, bookings and blocked times once for all days.

