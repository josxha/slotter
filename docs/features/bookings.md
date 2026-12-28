# Bookings

Book a resource for a period, keep track of your bookings and cancel them. Staff can book for others, see all bookings and change them.

![Booking a 3D printer: resource, duration, day and free start times](../images/screenshots/book.png){ .screenshot }

## Book

**Book** in the navigation leads through the booking step by step:

1. **Resource**: choose a resource you may book. Filter by group, or choose **any** resource of a group when it does not matter which one you get.
2. **Options**: choose the values the resource asks for, e.g. the material.
3. **Duration**: enter the hours or days, or pick a common duration.
4. **Day**: the calendar offers only days with a free start time. Notes show [blocks](blocks.md) of the resource in that month, e.g. maintenance, and how far ahead the resource can be booked.
5. **Start time**: all free start times of the day, each with its end. With **any**, you then choose one of the resources that are free at that time.
6. **Details**: add a note, answer the questions of the resource and of the operator (e.g. accept the terms of use), and decide whether you want a reminder email. The price is shown before you book.

After booking, the booking page opens and you receive a confirmation email. If someone else took the time in the meantime, you choose another start time.

Staff with "Book for others" first choose whom the booking is for. Resources, options and free times then follow that user's access and opening hours.

The [booking calendar](booking-calendar.md) is another way to start a booking: drag over free time and continue with the details.

## Your bookings

**Bookings** lists your bookings that have not ended, with an option to show cancelled ones, and your [event registrations](events.md#register).

## Booking page

The booking page shows time, resource and options, price, your answers and until when you can cancel. A history lists who created, changed or cancelled the booking and when, with the changed values.

![Booking page with details, price and history](../images/screenshots/booking-page.png){ .screenshot }

After the end, the booking page also takes [feedback](booking-fields.md#feedback-and-completion).

## Cancel

Users cancel their own bookings on the booking page until the cancellation deadline of the resource, e.g. one day before the start. Staff with "Book for others" and "View bookings" cancel bookings of others until the end. The user always gets an email.

## All bookings (staff)

With "View bookings", **Bookings** has a second tab **All bookings**: the bookings of all users, filtered by period, resource, payment status or a search for user or booking number.

![All bookings with filters](../images/screenshots/all-bookings.png){ .screenshot }

## Change a booking (staff)

Staff with "Book for others" can change their own bookings and, with "View bookings", those of other users: resource, options, time, note and answers. A running booking can be extended. The change is checked like a new booking, the price is recalculated and the user gets an email. Other users cancel and book again instead.

## Payment status

Slotter does not collect payments. For bookings with a price, staff with "Book for others" mark them as paid or not paid, e.g. after payment at the desk. The status shows in the lists and the history. Bookings charged to a [budget](budgets.md) count as paid via the budget.

A booking with a price is valid only once it is paid. Until then it **awaits payment**: it holds the resource, and the booking page shows the deadline, the open amount and how to pay. Bookings paid in full when saved, by a budget or the [wallet](wallets.md), and free bookings are confirmed at once. A booking that is not paid by the deadline is cancelled automatically with the reason "not paid in time" and the resource is free again. The deadline is set by the operator ([Configuration](../get-started/configuration.md#payments)), but never later than the start. **All bookings** can be filtered by "awaiting payment".

## Emails

The user the booking is for receives emails on booking, change and cancellation, when an awaited payment arrives or the booking expires unpaid, and an optional reminder before the start of a confirmed booking. When to send the reminder is set by the operator ([Configuration](../get-started/configuration.md#bookings)).

## Bookings of events

[Events](events.md) book the resources they use. These bookings belong to the event, not to a user: they show the event name instead of a user, do not appear in anyone's own bookings and change only through the event.

## Rules

[Bookings spec](https://github.com/josxha/slotter/blob/main/openspec/specs/bookings/spec.md), [booking UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/booking-ui/spec.md), [booking attributes spec](https://github.com/josxha/slotter/blob/main/openspec/specs/booking-attributes/spec.md), [booking emails spec](https://github.com/josxha/slotter/blob/main/openspec/specs/booking-emails/spec.md), [payment confirmation spec](https://github.com/josxha/slotter/blob/main/openspec/changes/require-payment-to-confirm/specs/payment-confirmation/spec.md).
