# Booking calendar

The booking calendar shows a day or a week with resources as rows and hours as columns. Use it to see when resources are free and to start a booking. Every signed-in user finds it under **Calendar**.

![Booking calendar with groups, bookings, a block and free rows](https://raw.githubusercontent.com/josxha/slotter/ee1db62df1727508925be05db8c2e25934b39449/docs/calendar.png){ .screenshot }

## Find a time

- Switch between **Day** and **Week**, move to the previous or next day or week, or pick a date. Days on which everything is closed are skipped.
- Show only some groups or resources. The address of the page keeps the view, so it can be bookmarked or shared.
- Changes by other users appear within seconds without reloading.

## What the grid shows

- Your own bookings, bookings of others (with names only for staff), events and blocks.
- A resource with several instances shows how many are still free: its bookings fill as few rows as possible, followed by a free row.
- Times outside your opening hours are hatched, past times shaded. Coloured [opening hours](opening-hours.md) appear as bands, explained in the legend.

On phones the week view lists the days below each other and the hours scroll sideways.

![Week view on a phone](https://raw.githubusercontent.com/josxha/slotter/0c7863a5392d31f46da060925f2fb7471e9b5d7b/140/after-week.png){ .screenshot width="320" }

## Book from the calendar

On resources you may book, click a free slot or drag across free slots. [Book](bookings.md#book) then opens with resource, day and time filled in, at the details step. If the time cannot be booked, a message says why. With a keyboard, open the resource name to book it on the booking page.

## Rules

[Booking calendar spec](https://github.com/josxha/slotter/blob/main/openspec/specs/booking-calendar/spec.md).
