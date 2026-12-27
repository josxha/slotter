## Why

"All bookings" filters by a "from" and "to" date with "from" set to today. The management view of events only offers "current and upcoming / past / all", so staff cannot narrow the list to a specific week or month. The participant overview has "from" and "to" fields that add nothing: it lists only events that have not ended, and the "from" field stays empty.

## What Changes

- The view "Manage" of `/events` replaces the period select with "from" and "to" date fields. Default: from today, open end.
- An event is listed when its period overlaps the chosen range; running events stay visible.
- Clearing "from" removes the lower limit (past events), clearing "to" the upper limit.
- The view "Manage" is sorted by start ascending by default.
- The participant overview loses its "from" and "to" fields; it keeps the search and still lists only events that have not ended.

## Capabilities

### New Capabilities

### Modified Capabilities

- `event-management-ui`: "Event list" filters by a date range instead of a period select.
- `event-registration-ui`: "Events overview for participants" has no period filter.

## Impact

- `EventService.GetAllAsync` and `EventListFilter`: date range instead of `EventPeriod`.
- `EventManageList.razor`, `EventsPage.razor` (date fields removed).
- bUnit and service tests, acceptance step bindings for the new scenarios.
- `docs/features/events.md`.
