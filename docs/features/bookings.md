# Bookings

Book one or more resources for one time range, see your upcoming bookings, cancel them, and (staff) list all bookings and change bookings of other users.

## Book

Path: **Book** (`/book`). Shown to holders of "Book resources" or "Book for others". Holders of "Book for others" first choose in **Book for** whom the booking is for (**For me** fills in yourself). Resources, options and free times then follow that user's access and opening hours ("Book without access" offers all resources). A link `/book?resource=<id>` preselects a resource; `&start=<yyyy-MM-ddTHH:mm>&end=<yyyy-MM-ddTHH:mm>` also preselects day, duration and start time and opens the details step if that time is free ([Booking calendar](booking-calendar.md) uses this).

The page shows one step after the other:

1. **Resources**: select one or more resources. The list shows the resources you have booking access to. Select **Groups** to show only their resources; selected resources stay shown. For a selected group with at least two resources you have access to, **any** is shown directly before its resources: select it when any resource of the group will do. It replaces the single resources of that group in the selection and the other way round.
2. **Duration**: enter the hours or select 1 to 4 hours. The duration follows the common slot grid of the selected resources (e.g. 15 and 30 minutes → steps of 30 minutes) and is at least the longest minimum duration. For **any**, the shortest minimum among the resources of the group counts.
3. **Day**: the calendar starts with the current month. Only days with at least one free start time can be selected. A note shows when the month has none. Above the calendar, a note lists the [blocked times](blocked-times.md) of the selected resources in the shown month with period and reason.
4. **Start time**: every free start of the day as "start–end". A start is free if all selected resources are open for the whole time and not booked out or blocked, and the start lies in the running slot or later. Buffer times of a resource keep time free around its bookings. For **any**, one resource of the group is enough.
5. **Resource** (only with **any**): after selecting a start time, select one of the resources of the group that are free at that time, with price per hour. The first one is preselected. If none is free any more (booked meanwhile), the page returns to the start times.
6. **Details**: select a value for each option of a selected resource (e.g. "Material"; `*` marks required options, only values you may use are listed), enter a note (at most 2000 characters), fill in the booking attributes the operator configured (e.g. accept the terms of use, "Paid via") and switch off **Send reminder** if needed; the text below it says how long before the start the reminder is sent. The price per resource and the total are shown. **Book** is enabled when the booking is possible.

Holders of "Ignore buffer times" or "Ignore minimum duration" are offered times that break these rules; the details step shows a warning and the booking can still be saved.

If someone else booked the time in the meantime, saving returns to the start times of the day; the taken time is no longer offered.

All selected resources are booked together or not at all. After saving, the booking page opens and a confirmation email is sent to the user the booking is for.

## Bookings

Path: **Bookings** (`/bookings`). Lists your bookings that have not ended, by start. **Show cancelled** includes cancelled bookings. Select a booking to open it.

Below, **Events** lists your [event registrations](events.md#register) for events that have not ended, with a link to the event page. With **Show cancelled**, cancelled registrations are listed with their reason.

## All bookings

Holders of "View bookings" and administrators see the tabs **My bookings** and **All bookings** on **Bookings**. **All bookings** lists the bookings of all users, by start, 25 per page. Filters: from and to date (default from today), resource, user (username, email or full name), payment status and **Show cancelled**.

## Booking page

`/bookings/<id>` shows time, user, booking user, note, attributes, reminder setting, cancellation deadline, resources with option values and prices. Open to the user the booking is for, holders of "View bookings" and administrators. "Book for others" alone does not open bookings of other users, also not bookings you made for them.

**History** lists the creation, every change and the cancellation with time and the user who made it, newest first. Open an entry to see the changed fields: removed lines in red with `−`, added lines in green with `+`. Changes made before the history existed are not listed.

## Payment status

Bookings with a total above 0 show **paid** or **not paid** on the booking page and in both lists. Holders of "Book for others" use **Mark as paid** or **Mark as not paid** on the booking page, e.g. after payment at the desk; the page shows when and by whom. Each change appears in the history and the [event log](event-log.md). Slotter does not collect payments. **All bookings** also filters by payment status. Rules: [payment status in the bookings spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-booking-payment-status/specs/bookings/spec.md).

## Cancel

**Cancel booking** on the booking page, after confirmation. The resources become free; the booking stays visible as cancelled and the user receives an email.

| Who | Until |
|---|---|
| The user the booking is for | The cancellation deadline of its resources before the start (longest deadline if several). Not at all if a resource has no deadline. |
| Holders of "Book for others" and "View bookings" (bookings of other users) | The end of the booking. |
| Administrators | The end of the booking. |

The deadline is set per resource ([Resources](resources.md)), default one day.

## Change (staff)

Holders of "Book for others" change their own bookings and, with "View bookings", bookings of other users with **Edit** (`/bookings/<id>/edit`) until the end: resources, options, time, note, attributes and reminder. The edit form keeps start and end date and time fields, so that a running booking can be extended. The change is checked like a new booking; a start that already passed may stay. The form offers the resources and option values the booking's user may use (for other users: all with "Book without access"). Prices are recomputed and the user receives an email. If someone else changed or cancelled the booking after you opened the form, saving fails: reload and enter the change again. Other users cannot change their own bookings: cancel and book again.

## Emails

| Email | When |
|---|---|
| Confirmation | After saving a booking. |
| Reminder | The configured lead time before the start (`Bookings:ReminderLeadMinutes`, default one day), if **Send reminder** is on and the booking was made before that time. |
| Changed, cancelled | After a change or cancellation. A cancellation for a blocked time or an event names its period and reason or event name. |

Emails are sent to the user the booking is for, in the language of the request that created the booking. Settings: [Configuration](../get-started/configuration.md#bookings).

## Bookings of events

Bookings that an [event](events.md) makes for its responsible user show "Event: name" in the lists and a note on the booking page, with a link to the event for users who may view it (see [Events](events.md)). They cannot be changed or cancelled there; change or cancel the event instead.

## Rules

[bookings spec](https://github.com/josxha/slotter/blob/main/openspec/specs/bookings/spec.md), [booking attributes spec](https://github.com/josxha/slotter/blob/main/openspec/specs/booking-attributes/spec.md), [booking emails spec](https://github.com/josxha/slotter/blob/main/openspec/specs/booking-emails/spec.md), [booking UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/booking-ui/spec.md).
