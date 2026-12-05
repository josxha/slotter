## Context

`/book` (`BookingWizard`) asks resources, duration, day, start time and details. `BookingSlots.FreeStarts(day, duration, resources, now)` returns starts at which every selected resource fits. Groups (`Resource.GroupId`, one group per resource) only order and filter.

## Goals / Non-Goals

Goals: time first for interchangeable resources, without a second booking page. Non-goals: automatic assignment, group setting "interchangeable", changes to the booking model.

## Decisions

### D1 One flow, "any" as a selectable item
The resource step selects items. An item is a single resource or "any of group G". The "any" chip appears for each selected group chip whose bookable resources (for the user) number at least two. Selecting "any of G" deselects single resources of G and the other way round. Why: both ways stay in one flow; users who want a specific machine change nothing. Alternative "two modes" (by resource / by time) rejected: two flows, a mode switch, and the same steps twice.

### D2 Candidates and free starts
Each item has candidates: a single resource is its own candidate; "any of G" has the resources of G the user may book (single resources of G cannot be selected at the same time, see D1). `FreeStarts` takes `IReadOnlyList<SlotItem>` (`SlotItem(IReadOnlyList<SlotResource> Candidates)`); a start is free if for every item at least one candidate fits (same per-resource checks as today). Resources of different items never overlap, so items are independent.
- Grid: least common multiple of the slot lengths of all candidates. Offered starts are then on the grid of every candidate.
- Minimum duration: for each item the smallest effective minimum of its candidates (on the grid); the overall minimum is the largest of these. A candidate with a longer minimum is simply not free for shorter durations.
- `GetFreeStartsAsync(actor, items, duration, from, to)` with `items` as lists of resource ids; it loads each resource once.

### D3 Resource choice step
After a start is chosen, the page shows per "any" item the free candidates as chips, sorted by name, first preselected, with price per hour. `BookingService.GetFreeResourcesAsync(actor, candidateIds, start, end)` returns the free candidates with the same checks. Then options and details load for the chosen resources and the request is built from them. A conflict on save returns to the start times (no message), as today; so does a group without a free resource when the start is selected (booked after the month was loaded).
- The selection state (chips as `ChipKey(ResourceId, GroupId)`, mutual exclusion, loaded resources, choices, chosen resources, request items) lives in `BookingSelection`, a plain class with unit tests. Deselecting drops the option values of resources no longer needed.
- Why preselect: users who do not care need no extra click; users who do care see the choice.

### D4 Preselection
`/book?resource={id}` keeps selecting a single resource. No URL for "any of group" in this change.

## Risks / Trade-offs

- [More candidates → more checks per month] → 31 days × 48 starts × up to ~10 candidates stays in the low milliseconds; bookings and schedules are loaded once per resource.
- [Grid of all candidates can hide starts that one candidate would allow] → Accepted; groups of interchangeable resources usually share the slot length.
