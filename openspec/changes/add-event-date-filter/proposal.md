## Why

"All bookings" filters by a "from" and "to" date with "from" set to today. The event lists differ: the participant overview filters from today but leaves the "from" field empty, and the management view only offers "current and upcoming / past / all", so staff cannot narrow the list to a specific week or month.

## What Changes

- The view "Manage" of `/events` replaces the period select with "from" and "to" date fields. Default: from today, open end.
- An event is listed when its period overlaps the chosen range; running events stay visible.
- Clearing "from" removes the lower limit (past events), clearing "to" the upper limit.
- The view "Manage" is sorted by start ascending by default.
- The participant overview shows today in the "from" field when it opens. Its rules stay the same.

## Capabilities

### New Capabilities

### Modified Capabilities

- `event-management-ui`: "Event list" filters by a date range instead of a period select.
- `event-registration-ui`: "Events overview for participants" gets a scenario that the default "from" is shown.

## Impact

- `EventService.GetAllAsync` and `EventListFilter`: date range instead of `EventPeriod`.
- `EventManageList.razor`, `EventsPage.razor`.
- bUnit and service tests, acceptance step bindings for the new scenarios.
- `docs/features/events.md`.
