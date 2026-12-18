# Booking calendar

The booking calendar shows one day or one week with resources as rows and hours as columns. Use it to see when resources are free and to start a booking. Path: **Calendar** (`/calendar`). Every signed-in user sees it; no permission is needed.

![Booking calendar with groups, bookings, a blocked time and free rows](../images/screenshots/calendar.png){ .screenshot }

## Navigation

- **Day** and **Week** switch the view; the browser remembers the choice. On the first visit wide screens show the week, phones the day. The week view shows one grid per day below each other, only for days on which a shown resource is open for any role or has a booking, all with the same hours. On narrow screens the hours scroll sideways; all days of the week scroll together, and the shown hours stay when you change the day, week or view.
- **Previous** and **Next** move by one week, or in the day view to the previous or next day on which a resource is open for any role or booked, so weekends and holidays are skipped. **Today** returns to the current day, the date field selects any day.
- **Groups**: select one or more resource groups to show only their resources. Without a selection all resources are shown.
- Day and groups are part of the address, e.g. `/calendar?date=2027-01-04&view=week&group=2`, so the view can be bookmarked or shared.

The calendar updates itself: changes by other users (bookings, blocked times, resources, opening hours) appear within a few seconds without reloading, and past time is shaded as it passes.

The hours shown span the opening hours of all shown resources on that day for any role and every booking of that day, in full hours. Times outside the opening hours that apply to you are hatched; past times are shaded.

Schedules with a colour (see [Opening hours](opening-hours.md)) show their open windows as background bands in the rows of their resources, for every user. A legend below the grid names the coloured schedules, e.g. green "Lab" and blue "Staff hours"; hovering a slot names the schedules open at that time.

## Rows

Resources are sorted by group, then by name. A resource with one instance has one row. A resource with several instances shows its bookings on as few rows as possible, followed by one free row, e.g. "Prusa MK4 (2×)" for two instances without any booking that day. If a blocked time blocks all instances, the free row is left out. The rows do not stand for physical instances; they show how much capacity is still free.

Entries in the grid:

| Entry | Shown text |
|---|---|
| Your own booking | In its own colour with **My booking** and its time, links to the booking; holders of "View bookings" and administrators see their name instead |
| Booking of another user | **Booked** and its time; holders of "View bookings" and administrators see the user's name and can open the booking |
| Buffer time | Marked before or after a booking; these slots are not free |
| Blocked time | **Blocked** with the public reason; a tooltip shows the blocked instances if not all are blocked |
| Booking or blocked time of an event | The event name, for everyone; blocked resources keep the blocked style. Users who may view the event (holders of "Manage events", participants, and users who may register) open the event page; otherwise the responsible user and holders of "View bookings" open the booking |

## Book from the calendar

On resources you may book, free slots show a hover state. Slots follow the resource's slot length: with 30 minutes a slot starts at :00 or :30.

- **Click** a free slot to select it, extended to the resource's minimum duration. If the minimum duration would reach a taken slot, nothing is selected.
- **Drag** from a start slot to an end slot to select a longer period. The selection stops at the first time that is not free. On touch screens, press and hold, then drag.

Releasing checks the time with the booking rules and opens [Book](bookings.md) with resource, day, duration and start time preselected, at the details step. If the time cannot be booked (e.g. it spans two different opening hours or was booked meanwhile), a message says so and the calendar stays open. Slots after closing cannot be selected; a booking that may end after closing is made on [Book](bookings.md).

Selecting a time needs a mouse, pen or touch. With the keyboard, open the resource name, which leads to [Book](bookings.md) with the resource preselected.

## Rules

[booking-calendar spec](https://github.com/josxha/slotter/blob/main/openspec/specs/booking-calendar/spec.md).
