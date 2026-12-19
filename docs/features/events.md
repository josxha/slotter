# Events

An event, such as an introduction or a workshop, takes resources for a period. Resources it **uses** are booked for the event; resources it **blocks** cannot be booked meanwhile. Users can register for events. Every signed-in user finds them under **Events**; creating and managing events needs the permission "Manage events".

![Event list with a running introduction, a workshop with fee and a cancelled event](https://raw.githubusercontent.com/josxha/slotter/ee1db62df1727508925be05db8c2e25934b39449/docs/events.png){ .screenshot }

## Register

1. Open an event from **Upcoming**, the [booking calendar](booking-calendar.md), the [home page](home.md) or an email.
2. Answer the event's questions, if any.
3. Select **Register**.

Registration closes when the event starts or is full. You can cancel your registration until the start. Your registrations are listed under [Bookings](bookings.md#your-bookings). A fee is shown at registration; payment happens outside Slotter.

![Event page with registration form and participant list](https://raw.githubusercontent.com/josxha/slotter/ee1db62df1727508925be05db8c2e25934b39449/docs/event-page.png){ .screenshot }

## Create an event

1. Select **New event**, or **Copy** on an existing event.
2. Enter name, description, start and end. Any time is possible; slots and minimum durations of the resources do not apply.
3. Optionally limit the places and set a fee per participant.
4. Select the responsible user.
5. Select the resources the event uses and those it blocks, with all or some of their instances.
6. Choose who may register: nobody, all signed-in users, or holders of selected roles, e.g. a basic introduction as prerequisite for an advanced one. Optionally add questions and a role that participants get on completion.
7. Save.

![Registration settings of an event](https://raw.githubusercontent.com/josxha/slotter/0c7863a5392d31f46da060925f2fb7471e9b5d7b/113/registration-roles.png){ .screenshot }

Saving fails if a used resource is not available, e.g. because of a block or another event. Ordinary bookings that no longer fit are listed before saving: keep or cancel each one.

## Participants

Organizers see all registrations with the answers. They mark fees as paid, mark participants as completed (which can grant a role) and remove registrations with a reason.

## Change, cancel and delete

Changing an event updates its bookings and blocks and informs the participants of a new period. Cancelling an event frees its resources and cancels all registrations. Cancelled and ended events can be deleted. The event page keeps a history of all changes.

## Emails

Participants get emails on registration, removal, cancellation and changes of the period, and a reminder before the start. The responsible user is informed about new registrations and cancellations.

## Rules

[Events spec](https://github.com/josxha/slotter/blob/main/openspec/specs/events/spec.md), [event management UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/event-management-ui/spec.md), [event registration spec](https://github.com/josxha/slotter/blob/main/openspec/specs/event-registration/spec.md), [event registration UI spec](https://github.com/josxha/slotter/blob/main/openspec/specs/event-registration-ui/spec.md).
