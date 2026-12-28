# Events

An event, such as an introduction or a workshop, takes resources for a period. Resources it **uses** are booked for the event; resources it **blocks** cannot be booked meanwhile. Users can register for events. Every signed-in user finds them under **Events**; creating and managing events needs the permission "Manage events".

**Manage** filters by a period that starts today. Set "from" and "to" to see e.g. one month, or clear "from" to see past events.

![Event list with an introduction, a workshop with fee and a cancelled event](../images/screenshots/events.png){ .screenshot }

## Register

1. Open an event from **Upcoming**, the [booking calendar](booking-calendar.md), the [home page](home.md) or an email.
2. Answer the event's questions, if any.
3. Select **Register**.

An event can require a passed [quiz](quizzes.md): until you passed it, the event page shows **Take quiz** instead of **Register** and leads back to the event after the quiz. A pass that expires later does not cancel your registration.

Registration closes when the event starts or is full. You can cancel your registration until the start. Your registrations are listed under [Bookings](bookings.md#your-bookings). A fee is shown at registration; payment happens outside Slotter, or the fee is charged to a [budget](budgets.md) you belong to.

### Waiting list

When an event with limited places is full, **Notify me when a place becomes free** takes the place of **Register**. Joining asks no questions and takes no payment. When a place becomes free, everyone on the list gets an email and can register as usual. **Stop notifications** leaves the list. Entries that are still waiting end when the event starts.

![Event page of a full event with "Notify me when a place becomes free"](../images/screenshots/event-waiting-list.png){ .screenshot }

![Event page with registration form and participant list](../images/screenshots/event-page.png){ .screenshot }

## Create an event

1. Select **New event**, or **Copy** on an existing event.
2. Enter name, description, start and end. Any time is possible; slots and minimum durations of the resources do not apply.
3. Optionally limit the places and set a fee per participant, and assign the event to a [budget](budgets.md) that pays its resource bookings and receives the paid fees.
4. Select the responsible user.
5. Select the resources the event uses and those it blocks, with all or some members of a set. A resource can be both, e.g. one printer used and a second one kept free. Members of a set can be blocked, but not used.
6. Choose who may register: nobody, all signed-in users, or holders of selected roles, e.g. a basic introduction as prerequisite for an advanced one. Optionally add questions and roles that participants get on completion; you and the responsible user must hold these roles.
7. Optionally choose a [quiz](quizzes.md) that participants must have passed.
8. Optionally set a minimum number of participants and a deadline before the start, e.g. 4 participants 2 days before.
9. Save.

![Registration settings of an event](../images/screenshots/event-registration.png){ .screenshot }

Saving fails if a used resource is not available, e.g. because of a block or another event. Ordinary bookings that no longer fit are listed before saving: keep or cancel each one.

## Event templates

Recurring events, such as a weekly introduction, can start from a template. A template holds the values of an event with a duration instead of start and end, without a responsible user. Templates are managed with the permission "Manage event templates": open **Events**, then **Event templates** in the **Manage** view. This permission can also save an existing event as template.

Everyone who manages events sees all templates: select **New event** and pick a template from the dialog (or start empty), then choose the start. The end follows from the duration, and you are the responsible user. All values can be changed before saving. The event is checked like any new event: you and the responsible user must hold its completion roles, and the responsible user must be allowed to book the resources it uses. Later changes to a template do not change existing events.

![Event template form with duration and registration settings](../images/screenshots/event-template.png){ .screenshot }

## Participants

Organizers see all registrations with the answers and the waiting list. They mark fees as paid, mark participants as completed (which can grant a role) and remove registrations and waiting-list entries with a reason. Adding places registers the next people from the waiting list.

## Change, cancel and delete

Start and end are fixed once an event is saved, because participants registered for that date. Other changes update its bookings and blocks. Cancelling an event frees its resources and cancels all registrations. An event with a minimum number of participants is cancelled automatically if fewer people are registered at its deadline; until then its page shows the minimum and the deadline. Cancelled and ended events can be deleted. The event page keeps a history of all changes.

## Emails

Participants and people on the waiting list get emails on registration, removal and cancellation; participants also get a reminder before the start. The responsible user is informed about new registrations and cancellations, sees the event on their home page and opens its bookings from the event page.

## Rules

[Events spec](https://github.com/josxha/slotter/blob/main/openspec/specs/events/spec.md), [event management UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/event-management-ui/spec.md), [event registration spec](https://github.com/josxha/slotter/blob/main/openspec/specs/event-registration/spec.md), [event registration UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/event-registration-ui/spec.md), [event waiting list spec](https://github.com/josxha/slotter/blob/main/openspec/specs/event-waiting-list/spec.md), [event minimum participants spec](https://github.com/josxha/slotter/blob/main/openspec/specs/event-minimum-participants/spec.md), [event templates spec](https://github.com/josxha/slotter/blob/main/openspec/specs/event-templates/spec.md), [event template management UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/event-template-management-ui/spec.md).
