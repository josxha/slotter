# Bookings

Book one or more resources for one time range, see your upcoming bookings, cancel them, and (staff) change bookings of other users.

## Book

Path: **Book** (`/book`). Shown to holders of "Book resources"; you always book for yourself here. Holders of only "Book for others" do not see the page; they change bookings of other users from the booking page. A link `/book?resource=<id>` preselects a resource.

1. Select one or more resources. **Group** filters the list. The list shows the resources you have booking access to.
2. Select a value for each option of a selected resource (e.g. "Material"). Options marked with `*` are required. Only values you may use are listed.
3. Select start date, start, end date and end. The times follow the common slot grid of the selected resources (e.g. 15 and 30 minutes → every 30 minutes). The start may lie in the running slot, not in an earlier one.
4. Optional: enter a note (at most 2000 characters) and switch off **Send reminder**.
5. Fill in the booking attributes the operator configured (e.g. accept the terms of use, "Paid via"). Required fields are marked with `*`.
6. **Check and price** shows every rule violation and the price per resource and in total while you edit. **Book** is enabled when the booking is possible.

All selected resources are booked together or not at all. After saving, the booking page opens and a confirmation email is sent to the user the booking is for.

## My bookings

Path: **My bookings** (`/bookings`). Lists your bookings that have not ended, by start. **Made for others** lists bookings you made for other users. **Show cancelled** includes cancelled bookings. Select a booking to open it.

## Booking page

`/bookings/<id>` shows time, user, booking user, note, attributes, reminder setting, cancellation deadline, resources with option values and prices. Open to the user the booking is for, the booking user, holders of "Book for others" and administrators.

## Cancel

**Cancel booking** on the booking page, after confirmation. The resources become free; the booking stays visible as cancelled and the user receives an email.

| Who | Until |
|---|---|
| The user the booking is for | The cancellation deadline of its resources before the start (longest deadline if several). Not at all if a resource has no deadline. |
| Holders of "Book for others" (bookings of other users) | The end of the booking. |
| Administrators | The end of the booking. |

The deadline is set per resource ([Resources](resources.md)), default one day.

## Change (staff)

Holders of "Book for others" change bookings of other users with **Edit** (`/bookings/<id>/edit`) until the end: resources, options, time, note, attributes and reminder. The change is checked like a new booking; a start that already passed may stay. The form offers the resources and option values the booking's user may use (all with "Book without access"). Prices are recomputed and the user receives an email. If someone else changed or cancelled the booking after you opened the form, saving fails: reload and enter the change again. Nobody changes their own bookings: cancel and book again.

## Emails

| Email | When |
|---|---|
| Confirmation | After saving a booking. |
| Reminder | The configured lead time before the start (`Bookings:ReminderLeadMinutes`, default one day), if **Send reminder** is on and the booking was made before that time. |
| Changed, cancelled | After a change or cancellation. |

Emails are sent to the user the booking is for, in the language of the request that created the booking. Settings: [Configuration](../operations/configuration.md#bookings).

## Rules

[bookings spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-resource-booking/specs/bookings/spec.md), [booking attributes spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-resource-booking/specs/booking-attributes/spec.md), [booking emails spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-resource-booking/specs/booking-emails/spec.md), [booking UI spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-resource-booking/specs/booking-ui/spec.md).
