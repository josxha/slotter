# Events

An event, such as an introduction or a workshop, occupies resources for a period. Resources it **uses** are booked for the responsible user and count as usage; resources it **blocks** cannot be booked meanwhile. Users register for events with registration on. Path: **Events** in the main navigation (`/events`), for all signed-in users. Creating and managing events requires the permission "Manage events". Give it to everyone who organizes events; they create and manage the events themselves.

![Event list with a running introduction, a workshop with fee and a cancelled event](../images/screenshots/events.png){ .screenshot }

## Upcoming events

The tab **Upcoming** lists scheduled events that have not ended and that you may register for or are registered for, earliest first, with period, fee, free places and your registration. Filter by period (from, to) and search term (name and description). Events without registration and events restricted to roles you do not hold are not listed.

## Register

1. Open an event from **Upcoming**, from the [booking calendar](booking-calendar.md) or from the link in an email.
2. Answer the questions of the event, if any. Required questions are marked; a question can link to a page, e.g. an online test.
3. Keep or switch off **Send reminder**.
4. Select **Register**.

Registering needs no other permission. It is rejected if the event has started, has no place left, or is restricted to roles you do not hold. The fee shown at registration applies, even if the organizer changes it later. Payment happens outside Slotter.

**Cancel registration** is possible until the start; the place becomes free. You can register again later. Your registrations are listed in [Bookings](bookings.md#bookings) under **Events**.

![Event page with registration form and participant list](../images/screenshots/event-page.png){ .screenshot }

## Manage events

The tab **Manage** (permission "Manage events") shows name, period, used and blocked resources (with "n of m" if not all instances), places, fee per participant and responsible user. Select a column header to sort by that column, or search by name, resource or responsible user. A running event is marked **Running**. Filters:

- **Period**: "Current and upcoming" (default, earliest first), "Past" or "All" (latest first).
- **Show cancelled**: also list cancelled events with their reason.

Each row offers **Copy**, and **Cancel event** for scheduled events that have not ended or **Delete** for cancelled and ended ones.

## Create or edit an event

1. Select **New event**, an event in the list, or **Copy** on an event.
2. Enter name and, optionally, a description.
3. Enter start and end date and time. Any minute is allowed, e.g. 09:45–11:15; slots and minimum durations of the resources do not apply. The start cannot lie in the past; a running event keeps its start when you change other values. Changing the start moves the end and keeps the duration; an end before the start moves the start.
4. Optionally enter the number of places and a fee per participant (empty = free).
5. Select the responsible user (default: you). Search by name, user name or email; only active accounts are offered.
6. Select resources under **Uses** and **Blocks**. **Add group** adds all resources of a group. A resource can be in only one of the two lists.
7. For resources with more than one instance, switch off **All n instances** and enter how many the event uses or blocks.
8. Under **Registration**, choose **No registration required**, **All signed-in users can register** or **Only holders of selected roles can register** (e.g. a basic introduction as prerequisite for an advanced one; select the roles). With registration:
    - **Role on completion**: optional role that participants get when marked as completed. Only roles whose permissions you hold yourself; not "Administrator".
    - **Registration questions**: up to 10 questions of type checkbox, text or selection, each optional or required, with an optional link.
9. Save.

Saving is rejected if:

- registration access "selected roles" has no role, or the completion role has permissions you do not hold;
- the places are fewer than the registered participants, or registration is switched off while participants are registered;
- a used resource cannot be booked by the responsible user for the period: no booking access, no permission "Book resources", or outside the opening hours that apply to that user;
- the resource is not available: its instances are taken by blocked times or by other events. The message names each blocked time (period, reason) or event.

Ordinary bookings do not prevent saving. Those that no longer fit are listed under **Affected bookings**, as for [blocked times](blocked-times.md#affected-bookings): keep or cancel each one, then **Confirm and save**.

**Copy** opens a new event with all values of the original; change the date and save. Nothing is saved before that.

Ended and cancelled events open read-only.

## Bookings and blocked times of an event

- Each used instance is one booking for the responsible user with price 0 and without reminder. It appears in **My bookings** and **All bookings** on **Bookings** marked with the event name.
- Each blocked resource is one blocked time with the event name as reason. It appears under **Blocked times** marked with the event name, without edit actions.
- Moving the event, changing its resources or the responsible user updates these bookings and blocked times. The booking history shows each change.
- They cannot be changed or cancelled on the booking or blocked time pages; change the event instead.
- No booking or blocked time emails are sent for them.

## Participants

On the event page, holders of "Manage events" see all registrations with time, answers, fee and status. Search by name or email, or sort by name, registration, payment or completion:

- **Paid**: mark the fee as paid (only for a fee above 0).
- **Completed**: available from the start of the event. Marking adds the completion role of the event, if any; you need every permission the role has at that moment. Removing the mark keeps the role.
- **Remove**: cancels a registration until the end of the event, with an optional reason. The participant gets an email.

Cancelled registrations stay in the list with time, user and reason.

## Cancel and delete

**Cancel event** asks for a reason (at most 500 characters). Cancelling cancels the event's bookings, removes its blocked times and cancels all registrations; the resources are free again. The event stays in the list with "Show cancelled" on.

**Delete** removes a cancelled or ended event after confirmation. A scheduled event must be cancelled first.

## Emails

The responsible user gets an email when someone else creates an event for them or makes them responsible, and when someone else cancels their event. The link opens the event for users with "Manage events", otherwise **Bookings**. Users whose bookings are cancelled because of an event get the cancellation email naming the event.

Participants get an email when they register (with fee and answers), when they are removed, when the event is cancelled and when its period changes, and a reminder before the start like for bookings. Confirmation and reminder use the language of the registration. The responsible user gets an email when someone registers or cancels their registration, with the free places.

## Deleted resources and accounts

Deleting a resource removes it from its events; the change is recorded as "event changed". Deleting the responsible user's account keeps the event and its bookings, shown as "deleted user", also with "delete owned data". Deleting a participant's account deletes their registrations. A role cannot be deleted while an event that has not ended uses it for registration or as completion role.

## History

The event page lists every change of the event, including registration settings,, newest first, with time and user: created, changed, cancelled with reason, and resources removed by deleting a resource. Select a change to see the old and new value of each changed field: removed lines in red with "−", added lines in green with "+". Saving without changes adds no entry. The history is deleted together with the event.

## Event log

Creating, changing, cancelling and deleting an event is recorded with name, period and resources; changes list old and new values, cancellations the reason. Registrations, cancellations of registrations (with reason) and completions are recorded with participant, event name and period.

## Rules

[events spec](https://github.com/josxha/slotter/blob/main/openspec/specs/events/spec.md), [event management UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/event-management-ui/spec.md), [event registration spec](https://github.com/josxha/slotter/blob/main/openspec/specs/event-registration/spec.md), [event registration UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/event-registration-ui/spec.md); changes in [refine-event-form](https://github.com/josxha/slotter/tree/main/openspec/changes/refine-event-form/specs).
