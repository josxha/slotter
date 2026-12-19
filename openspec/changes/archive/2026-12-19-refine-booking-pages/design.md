## Context

`BookingFormat.Interval` gives "Monday, 4 January 2027, 13:00–14:00" or "g – g" for several days; lists and the details page use it. `BookingWizard.razor` labels start times "t–t" or "t–g" and shows blocked-time and event notes as a warning alert. The "All bookings" search matches user name, email and full name.

## Decisions

- **List interval**: new `BookingFormat.ShortInterval` ("d t–t", or "d t – d t" over days; midnight end of the start day counts as same day, as in `Interval`). Lists use it; the details page keeps `Interval` (app-layout scenario "Booking until midnight"). Rule for all short formats: "t–t" without spaces, a dash next to a date gets spaces ("t – ddd dd.MM. t").
- **ID**: column in "All bookings" only; "My bookings" stays without it, users find the ID of their own booking on its details page (first row). The search adds `b.Id == n` when the term parses as an integer.
- **Start time label**: end on a later day → `"{ddd} {dd.MM.}" + t` via a culture-aware month/day pattern without year (`MonthDayPattern` is long-form, so the short date pattern with the year part removed is used). .NET returns German abbreviated weekdays without the period ("Mi"), so weekday and date are joined by the resx string `Book_EndWeekdayDate` (de "{0}. {1}").
- **Notices**: `GetBlockedTimesAsync` returns only blocked times that block all instances of a resource; a booking takes one instance, so a partial block never prevents it. `BlockedTimeNotice` carries the resource ID. One alert per note; severity from the current selection: warning if the note's resource is the resource of the booking (`BookingSelection.Input()`: the selected resource, or the chosen one of "any") and its interval overlaps start + duration, else info. Recomputed when the selection changes; no server call.
- **When a warning shows**: offered start times never overlap a shown note of the booked resource, so a warning appears only if the blocked time was added after the start was selected and the notes were reloaded (e.g. by changing the month); saving then fails with a conflict.

## Risks / Trade-offs

- [Removing the year from a culture's short date pattern] → strip `y` tokens and the adjacent separator; unit tests for de and en.
