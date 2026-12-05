# Booking calendar

The booking calendar shows one day with resources as rows and hours as columns. Use it to see when resources are free and to start a booking. Path: **Calendar** (`/calendar`). Every signed-in user sees it; no permission is needed.

![Booking calendar with groups, bookings, a blocked time and free rows](../images/screenshots/calendar.png){ .screenshot }

## Navigation

- **Previous** and **Next** move by one day, **Today** returns to the current day, the date field selects any day.
- **Groups**: select one or more resource groups to show only their resources. Without a selection all resources are shown.
- Day and groups are part of the address, e.g. `/calendar?date=2027-01-04&group=2`, so the view can be bookmarked or shared.

The hours shown span the opening hours of all shown resources on that day, in full hours. Times outside a resource's opening hours are hatched; past times are shaded.

## Rows

Resources are sorted by group, then by name. A resource with one instance has one row. A resource with several instances shows its bookings on as few rows as possible, followed by one free row, e.g. "Prusa MK4 (2×)" for two instances without any booking that day. The rows do not stand for physical instances; they show how much capacity is still free.

Entries in the grid:

| Entry | Shown text |
|---|---|
| Your own booking | **My booking**, links to the booking |
| Booking of another user | **Booked**; holders of "View bookings" and administrators see the user's name and can open the booking |
| Blocked time | **Blocked** with the public reason; a tooltip shows the blocked instances if not all are blocked |

## Book from the calendar

On resources you may book, free times show a hover state:

- **Click** a free slot to select it with the resource's minimum duration.
- **Drag** from a start slot to an end slot to select a longer period. The selection stops at the first time that is not free. On touch screens, press and hold, then drag.

Releasing opens [Book](bookings.md) with resource, day, duration and start time preselected, at the details step.

## Rules

[booking-calendar spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-booking-calendar/specs/booking-calendar/spec.md).
