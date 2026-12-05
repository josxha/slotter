## Context

Bookings (`Booking`, `BookingItem`) and blocked times (`BlockedTime`, `BlockedTimeResource`) already exist. `BookingService.SlotResourceAsync` loads a resource with its applicable schedules (`BookingRules.ApplicableScheduleIds`) and booked intervals for one party; `OpeningHoursCalculator.GetDay` gives the windows of a schedule on a date. Visibility of booking details is `BookingActor.MayViewAll` ("View bookings" or administrator) or own booking (`MaySee`). The booking page already has group filter chips.

## Goals / Non-Goals

**Goals:**
- Show the occupancy of all resources for one day without exposing personal data to users without "View bookings".
- Reuse the existing visibility and opening-hours logic.

**Non-Goals:**
- Week or month views, drag and drop, booking from a grid cell, anonymous access.

## Decisions

### D1 Own component instead of a scheduler library
The grid is a Razor component: one CSS grid row per lane, entries positioned by percentage of the shown time range. MudBlazor has no resource timeline; scheduler packages (e.g. Radzen, Syncfusion) add a second UI framework or a commercial license for a single view.
- Alternative: FullCalendar via JS interop. Rejected: resource timeline is a premium plugin.

### D2 Data shape without personal data by default
`BookingCalendarService.GetDayAsync(actor, date, groupIds)` returns `CalendarDay(Range, Rows)`; a row has the resource, `CanBook`, closed periods and lanes; an entry has start, end, kind (`Booking`, `OwnBooking`, `Blocked`), booking id only for own bookings or when `MayViewAll`, user name only when `MayViewAll`, reason for blocked times. Data for other users' bookings is never loaded into the entry, so the component cannot render it by mistake. Tested at service level.

### D3 Lanes
`CalendarLanes.Assign(instances, entries)`: entries sorted by start, then longer first; each goes to the first lane whose last entry ended at or before its start. A blocked time with k blocked instances is expanded to k entries. Lane count = max(instances, lanes needed); more lanes than instances happen only with bookings kept over a blocked time. Pure static code, unit-tested.

### D4 Shown time range
Range = earliest opening to latest closing on that date over the applicable schedules of the viewer for the shown resources, extended to cover bookings of that day, rounded to full hours. If no resource opens and no booking exists, the page shows "No resource is open on this day." Blocked times are clipped to the range. Closed periods per row are the gaps between the union of the viewer's applicable windows for that resource.

### D5 Resources shown
All resources, sorted by group (no group last) then name, including resources the viewer may not book: occupancy is the purpose. `CanBook` (same rule as `GetBookableResourcesAsync` for oneself) only controls the link to `/book?resource={id}`.

### D6 URL state
`/calendar?date=yyyy-MM-dd&group=1&group=2`. Navigation updates the URL with `NavigateTo(replace: true)`, so links can be shared and the browser back button leaves the page.

### D7 Labels
Own booking: "My booking". Other booking without "View bookings": "Booked". With "View bookings": full name of the user the booking is for, else user name, "Deleted user" when the account is gone. Blocked: "Blocked: {reason}", "1 of 2 instances" for partial blocks in the tooltip. Times in the tooltip use `BookingFormat`.

## Risks / Trade-offs

- [Many resources] → one query for bookings and one for blocked times of the day across all shown resources; schedules come from the catalog cache.
- [Narrow screens] → the grid scrolls horizontally with a sticky resource column.
- [Lane is not a physical instance] → lanes are a layout only; docs say so.

## Migration Plan

None (no schema change).
