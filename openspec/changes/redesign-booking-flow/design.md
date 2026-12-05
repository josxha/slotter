## Context

`/book` and `/bookings/{id}/edit` share `BookingForm.razor`: resource multi-select with group filter, date and time selects on the common grid, options, note, attributes, reminder, and a live check that calls `BookingService.CheckAsync` on every change. The rule check (`BookingRules.Check`, `FitsOpeningHours`) and the conflict sweep (`BookingConflicts.Check`) are pure.

## Evaluation

The cal.com-like flow is feasible with the existing stack and no new dependency:
- Chips: `MudChipSet` with `SelectionMode.MultiSelection` for resources and groups.
- Calendar: `MudDatePicker` with `PickerVariant.Static` and `IsDateDisabledFunc`; month changes via `PickerMonthChanged` trigger loading availability for that month.
- Free start times: computed in memory from data the service already loads. A month has at most 31 days × (1440 / grid) candidate starts × selected resources; with a 30-minute grid and 3 resources that is under 4,500 opening-hours and conflict checks per month view, a few milliseconds.
- Effort: one pure function with tests, one service method, a new page; the edit form is reused unchanged.
- Limits: a booking that starts on one day and ends on a later day is chosen by its start day only; a duration longer than the opening hours yields no start time for "within opening hours" resources, which the page explains when the shown month has no free start time.

## Goals / Non-Goals

**Goals:** pick a free time without trial and error; same rules as today; no change to the booking service's save path.

**Non-Goals:** showing who booked; week views; drag and drop.

## Decisions

### D1 Steps on one page
`/book` shows the steps as sections that open in order (resources → duration → day → start time → details). Each section shows the current choice; changing it clears dependent later choices that are no longer valid (e.g. a new duration clears the start time, keeps the day if it still has free starts).
- Why one page: the browser back button and the URL stay simple; no step state to keep between pages.
- Alternative: `MudStepper`. Possible, but it hides earlier choices; sections keep the summary visible.

### D2 Duration input
A numeric field in hours with step = common grid / 60, minimum = longest effective minimum duration, plus chips for 1, 2, 3 and 4 hours that are on the grid. Stored as minutes.

### D3 Free start times
Pure `BookingSlots.FreeStarts(day, durationMinutes, IReadOnlyList<SlotResource>, now)` (grid = least common multiple of the slot lengths, computed inside), where `SlotResource` holds the resource, its applicable schedules for the target user and its booked intervals around the day. A start is free if `start + min(slot) > now` (same rule as "start not in the past"), the end lies on the slot grid of every resource (a grid that does not divide a day can miss it after midnight), `BookingRules.FitsOpeningHours` holds for one applicable schedule of every resource and `BookingConflicts.Check` is empty for every resource. `BookingService.GetFreeStartsAsync(actor, resourceIds, durationMinutes, from, to)` loads per selected resource its schedules and its bookings of the range once and returns the free starts per day; the calendar asks for the displayed month, the day step uses the cached result. After a change of resources or duration or a conflict on save, the page reloads the displayed month and the month of the selected day.
- Why reuse: the offered times and the save check cannot disagree except for races.
- Access and option values do not depend on the time, so they are checked in the details step and on save.

### D4 Details step and save
Options per resource, note, attributes, reminder and price as today, then `CreateAsync`. A `Conflict` result reloads the day's free starts and returns to the start time step.

### D5 Edit form unchanged
`BookingForm.razor` stays for `/bookings/{id}/edit` only. The resource select and group filter there stay as they are.
- Why: staff need exact times, unchanged past starts and extensions of running bookings, which a list of free starts does not cover.

## Risks / Trade-offs

- [Availability changes between display and save] → Save checks again (D4).
- [Large ranges of resources and fine grids] → Computation per month and selection only; cached per month while the selection is unchanged.
- [Two booking UIs] → The edit form serves staff only; both call the same service methods.
