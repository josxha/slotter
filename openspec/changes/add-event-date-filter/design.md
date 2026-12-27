## Context

`EventService.GetAllAsync` filters by `EventPeriod` (current and upcoming / past / all) and sorts past and all descending. `EventRegistrationService.GetOverviewAsync` already takes `From`/`To` as `DateOnly?` and applies "from today" when `From` is null, so the empty field still filters. `AllBookingsList` sets `from = Clock.Now.Date` on init.

## Decisions

- `EventListFilter(DateOnly? From, DateOnly? To, bool ShowCancelled)` replaces the period. Overlap like the overview: `End > from 00:00` and `Start < (to + 1 day) 00:00`; null means no limit. Always order by start ascending. `EventPeriod` is removed; the resx keys `Blocked_Period_*` stay, blocks still use them.
- Both pages set `from = Clock.Now.Date` (`LocalClock`) on init, as `AllBookingsList` does. The overview service keeps its own "not ended" rule, so a cleared "from" still hides ended events there.
- Alternative: keep `EventPeriod` and add dates. Rejected; two filters for the same thing.

## Risks / Trade-offs

- [Clearing "from" in "Manage" lists all events since the start, unpaged] → Same as the former "all"; paging is out of scope.
