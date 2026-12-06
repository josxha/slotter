# Events

An event, such as an introduction or a workshop, occupies resources for a period. Resources it **uses** are booked for the responsible user and count as usage; resources it **blocks** cannot be booked meanwhile. Path: **Events** in the main navigation (`/events`). Requires the permission "Manage events". Give it to everyone who organizes events; they create and manage the events themselves.

![Event list with a running introduction, a workshop with fee and a cancelled event](../images/screenshots/events.png){ .screenshot }

## List

The list shows name, period, used and blocked resources (with "n of m" if not all instances), places, fee per participant and responsible user. A running event is marked **Running**. Filters:

- **Period**: "Current and upcoming" (default, earliest first), "Past" or "All" (latest first).
- **Show cancelled**: also list cancelled events with their reason.

Each row offers **Copy**, and **Cancel event** for scheduled events that have not ended or **Delete** for cancelled and ended ones.

## Create or edit an event

1. Select **New event**, an event in the list, or **Copy** on an event.
2. Enter name and, optionally, a description.
3. Enter start and end date and time. Any minute is allowed, e.g. 09:45–11:15; slots and minimum durations of the resources do not apply. The start cannot lie in the past; a running event keeps its start when you change other values.
4. Optionally enter the number of places and a fee per participant (empty = free).
5. Select the responsible user (default: you). Search by name, user name or email; only active accounts are offered.
6. Select resources under **Uses** and **Blocks**. **Add group** adds all resources of a group. A resource can be in only one of the two lists.
7. For resources with more than one instance, switch off **All n instances** and enter how many the event uses or blocks.
8. Save.

Saving is rejected if:

- a used resource cannot be booked by the responsible user for the period: no booking access, no permission "Book resources", or outside the opening hours that apply to that user;
- the resource is not available: its instances are taken by blocked times or by other events. The message names each blocked time (period, reason) or event.

Ordinary bookings do not prevent saving. Those that no longer fit are listed under **Affected bookings**, as for [blocked times](blocked-times.md#affected-bookings): keep or cancel each one, then **Confirm and save**.

**Copy** opens a new event with all values of the original; change the date and save. Nothing is saved before that.

Ended and cancelled events open read-only.

## Bookings and blocked times of an event

- Each used instance is one booking for the responsible user with price 0 and without reminder. It appears in **My bookings** and **All bookings** marked with the event name.
- Each blocked resource is one blocked time with the event name as reason. It appears under **Blocked times** marked with the event name, without edit actions.
- Moving the event, changing its resources or the responsible user updates these bookings and blocked times. The booking history shows each change.
- They cannot be changed or cancelled on the booking or blocked time pages; change the event instead.
- No booking or blocked time emails are sent for them.

## Cancel and delete

**Cancel event** asks for a reason (at most 500 characters). Cancelling cancels the event's bookings and removes its blocked times; the resources are free again. The event stays in the list with "Show cancelled" on.

**Delete** removes a cancelled or ended event after confirmation. A scheduled event must be cancelled first.

## Emails

The responsible user gets an email when someone else creates an event for them or makes them responsible, and when someone else cancels their event. The link opens the event for users with "Manage events", otherwise **My bookings**. Users whose bookings are cancelled because of an event get the cancellation email naming the event.

## Deleted resources and accounts

Deleting a resource removes it from its events; the change is recorded as "event changed". Deleting the responsible user's account keeps the event and its bookings, shown as "deleted user", also with "delete owned data".

## History

The event page lists every change of the event, newest first, with time and user: created, changed, cancelled with reason, and resources removed by deleting a resource. Select a change to see the old and new value of each changed field: removed lines in red with "−", added lines in green with "+". Saving without changes adds no entry. The history is deleted together with the event.

## Event log

Creating, changing, cancelling and deleting an event is recorded with name, period and resources; changes list old and new values, cancellations the reason.

## Rules

[events spec](https://github.com/josxha/slotter/blob/main/openspec/specs/events/spec.md), [event management UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/event-management-ui/spec.md).
