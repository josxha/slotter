# event-registration Specification

## Purpose

Registration of signed-in users for events: settings, who may register, places, cancellation, removal, payment and completion marks, emails and reminders.

## Requirements

### Requirement: Registration settings
An event SHALL have registration on or off (default off). With registration on it SHALL have a registration access, "all signed-in users" (default) or "holders of at least one selected role", and zero or more completion roles. Saving with access "selected roles" and no role SHALL be rejected. The places of the event SHALL limit the registrations; no places = no limit.

#### Scenario: Introduction for a trained group
- **WHEN** an authorized user saves "Advanced 3D printing" with registration on, access restricted to role "3D printing basics", 5 places and completion role "3D printing advanced"
- **THEN** the event shows these registration settings

#### Scenario: Restricted without role
- **WHEN** an event is saved with registration access "selected roles" and no role
- **THEN** the save is rejected with a message at the registration access

#### Scenario: Several completion roles
- **WHEN** an authorized user saves "Workshop introduction" with registration on and completion roles "Workshop basics" and "Laser"
- **THEN** the event has the completion roles "Workshop basics" and "Laser"

### Requirement: Completion role
No completion role SHALL be `Administrator` or `Signed-in users`. Each completion role SHALL be held by the user who adds it and by the event's responsible user; holding the same permissions through other roles SHALL NOT count. Otherwise the save SHALL be rejected with a message at the completion roles. Completion roles the event already has SHALL be checked again only against a new responsible user.

#### Scenario: Role with more permissions than the organizer
- **GIVEN** role "Staff" holds "Manage users" and "assistant" does not
- **WHEN** "assistant" saves an event with completion role "Staff"
- **THEN** the save is rejected with a message at the completion roles

#### Scenario: Role without permissions the organizer does not hold
- **GIVEN** role "Laser" holds no permission and "assistant" does not hold "Laser"
- **WHEN** "assistant" saves an event with completion role "Laser"
- **THEN** the save is rejected with a message at the completion roles

#### Scenario: Responsible user without the role
- **GIVEN** "assistant" holds "Laser" and "ben" does not
- **WHEN** "assistant" saves an event with responsible user "ben" and completion role "Laser"
- **THEN** the save is rejected with a message at the completion roles

#### Scenario: Role for signed-in users as completion role
- **WHEN** an authorized user saves an event with completion role `Signed-in users`
- **THEN** the save is rejected with a message at the completion roles

### Requirement: Registration questions
An event SHALL have zero to 10 registration questions, each with a label (at most 200 characters), type `text` (maximum length 1–1000, default 200), `checkbox` or `select` (1–20 choices), a required flag and an optional link URL. A registration SHALL answer them like booking attributes (see booking-attributes, "Booking attribute values").

#### Scenario: Required checkbox
- **GIVEN** the event has the required checkbox question "I passed the online quiz"
- **WHEN** "jdoe" registers without checking it
- **THEN** the registration is rejected with a message at the question

### Requirement: Who may register
A signed-in user SHALL register for an event if it is scheduled, has registration on, has not started, has a place left, the user is not registered for it and the user has registration access (holds a selected role, or access is "all signed-in users"; `Administrator` always has access). The permission "Book resources" SHALL NOT be required. Otherwise the registration SHALL be rejected with the reason; users who may not view the event (see "Viewing an event") SHALL get "not found".

#### Scenario: Missing prerequisite role
- **GIVEN** "Advanced 3D printing" is restricted to "3D printing basics" and "jdoe" does not hold it
- **WHEN** "jdoe" tries to register
- **THEN** the registration is rejected with "not found"

#### Scenario: Manager without the role
- **GIVEN** the same event and "assistant" holds "Manage events" but not "3D printing basics"
- **WHEN** "assistant" opens the event
- **THEN** the page shows "no permission for this event" instead of "Register"

#### Scenario: New user without permissions
- **GIVEN** "Laser cutter introduction" with access "all signed-in users" and "max" holds no role
- **WHEN** "max" registers
- **THEN** "max" is registered

#### Scenario: Already started
- **GIVEN** the event started 10 minutes ago
- **WHEN** "jdoe" tries to register
- **THEN** the registration is rejected with "registration closed"

### Requirement: Places are never exceeded
Registrations SHALL be serialized per event so that the active registrations never exceed the places, also when users register at the same time. A full event SHALL reject registrations with "no places left".

#### Scenario: Last place taken concurrently
- **GIVEN** an event with 5 places and 4 registrations
- **WHEN** "jdoe" and "anna" register at the same moment
- **THEN** exactly one of them is registered and the other gets "no places left"

### Requirement: Registration data
A registration SHALL store the event, the user, the time, the answers with the question labels at the time of registration, the event's fee at the time of registration, the UI language of the request, a "send reminder" flag (default on, set by the user) and the status "registered" or "cancelled" with time and acting user. Later changes to the event's fee or questions SHALL NOT change stored registrations.

#### Scenario: Fee changed later
- **GIVEN** "jdoe" registered for a workshop with fee 20.00
- **WHEN** an authorized user changes the fee to 25.00
- **THEN** the registration of "jdoe" still shows 20.00

### Requirement: Registering again
Registering again after a cancellation SHALL replace answers, fee, language, reminder flag, budget and purpose and the paid and completed marks of the earlier registration. The event log SHALL keep the earlier registration and cancellation.

#### Scenario: Paid, cancelled and registered again
- **GIVEN** "jdoe" was marked as paid and then cancelled the registration
- **WHEN** "jdoe" registers again
- **THEN** the registration of "jdoe" is not marked as paid

#### Scenario: Registered again without a budget
- **GIVEN** "jdoe" registered with fee 20.00 charged to "Drone prototype" and then cancelled
- **WHEN** "jdoe" registers again without choosing a budget
- **THEN** the registration of "jdoe" is not paid and "Drone prototype" no longer counts the 20.00

### Requirement: Cancel own registration
A participant SHALL cancel their registration before the start of the event. The place SHALL become free. The participant SHALL be able to register again while the conditions of "Who may register" hold.

#### Scenario: Cancel and register again
- **GIVEN** "jdoe" is registered for an event tomorrow
- **WHEN** "jdoe" cancels and registers again
- **THEN** "jdoe" is registered once

### Requirement: Remove a participant
A user with "Manage events" SHALL remove a registered participant before the end of the event, with an optional reason (at most 500 characters). The registration SHALL become cancelled with acting user and reason.

#### Scenario: Participant did not pass the quiz
- **WHEN** "assistant" removes "jdoe" from "Laser cutter introduction" with reason "Quiz not passed"
- **THEN** the registration of "jdoe" is cancelled and "jdoe" receives an email with "Quiz not passed"

### Requirement: Event changes and registrations
Saving an event SHALL be rejected if its places are below its registered participants or registration is turned off while participants are registered. Changing access, completion roles or questions SHALL NOT affect existing registrations.

#### Scenario: Fewer places than participants
- **GIVEN** an event with 3 registered participants
- **WHEN** an authorized user saves it with 2 places
- **THEN** the save is rejected with a message at the places

### Requirement: Registrations of cancelled and deleted events
Cancelling an event SHALL cancel all its registrations. Deleting an event SHALL delete its registrations.

#### Scenario: Event cancelled
- **GIVEN** "jdoe" and "anna" are registered
- **WHEN** the event is cancelled with reason "Trainer ill"
- **THEN** both registrations are cancelled and both participants receive an email with "Trainer ill"

### Requirement: Completion
After the start of an event a user with "Manage events" SHALL mark registered participants as completed, with time and acting user. The mark SHALL add the participant to each completion role they lack. The acting user SHALL NOT need to hold these roles; they were checked when the event was saved. Removing the mark SHALL NOT remove roles. Cancelled registrations SHALL NOT be marked.

#### Scenario: Introduction completed
- **GIVEN** "Laser cutter introduction" with completion role "Laser" has started and "jdoe" is registered
- **WHEN** "assistant" marks "jdoe" as completed
- **THEN** "jdoe" holds "Laser" and may book "Laser cutter" restricted to "Laser"

#### Scenario: Several completion roles granted
- **GIVEN** "Workshop introduction" with completion roles "Workshop basics" and "Laser" has started, "jdoe" is registered and holds "Workshop basics"
- **WHEN** "assistant" marks "jdoe" as completed
- **THEN** "jdoe" holds "Workshop basics" and "Laser"

#### Scenario: Completion role with permissions the organizer lacks
- **GIVEN** "Staff training" with completion role "Staff" (holds "Manage users") has started, "assistant" holds "Manage events" but not "Manage users" and "jdoe" is registered
- **WHEN** "assistant" marks "jdoe" as completed
- **THEN** "jdoe" holds "Staff"

#### Scenario: Before the start
- **WHEN** "assistant" tries to mark a participant of an event that has not started
- **THEN** the change is rejected with "event has not started"

### Requirement: Payment mark
For registrations with a fee above 0, a user with "Manage events" SHALL mark the open amount as paid manually (with optional payment details, see bookings, "Manual payment") or as not paid, with time and acting user, unless it is charged to a budget; a charged registration SHALL be "paid via <budget>" (see budgets). Payments from the wallet SHALL count as for bookings (see wallets). The system SHALL NOT collect payments.

#### Scenario: Paid at the desk
- **GIVEN** "jdoe" registered for a workshop with fee 20.00
- **WHEN** "assistant" marks the fee as paid
- **THEN** the participant list shows "jdoe" as paid

#### Scenario: Charged registration
- **GIVEN** "jdoe" registered for a workshop with fee 20.00 charged to "Drone prototype"
- **WHEN** "assistant" tries to mark the fee as paid
- **THEN** the change is rejected and the participant list shows "paid via Drone prototype"

#### Scenario: Rest of a fee after the wallet
- **GIVEN** "jdoe" registered for a workshop with fee 20.00 with 15.00 from the wallet
- **WHEN** "assistant" marks the fee as paid with payment details "Card 7731"
- **THEN** the participant list shows "jdoe" as paid with 15.00 from the wallet and 5.00 manual

### Requirement: Viewing an event
A signed-in user SHALL view an event if they hold "Manage events", are responsible for it, are or were registered or on its waiting list, or may register for it apart from places and start. Everyone who may view the event SHALL see the number of free places; only holders of "Manage events" SHALL see who is registered. Others SHALL get "not found".

#### Scenario: Not allowed to register
- **GIVEN** "Advanced 3D printing" is restricted to "3D printing basics" and "jdoe" neither holds it nor is registered
- **WHEN** "jdoe" opens the event
- **THEN** "not found" is shown

#### Scenario: Responsible user
- **GIVEN** "assistant" is responsible for "Staff meeting", which has registration off, and does not hold "Manage events"
- **WHEN** "assistant" opens the event
- **THEN** the event is shown

#### Scenario: Former waiting user
- **GIVEN** "jdoe" was on the waiting list of "Advanced 3D printing" and no longer holds "3D printing basics"
- **WHEN** "jdoe" opens the event
- **THEN** the event is shown

### Requirement: Registration emails
The participant SHALL get an email when registering (name, period, description, fee, answers, link to the event page), when removed (with reason) and when the event is cancelled (with reason). The responsible user SHALL get an email when someone registers or cancels their own registration (name of the participant, free places). A failed delivery SHALL NOT undo the operation.

#### Scenario: Confirmation and notice
- **GIVEN** "assistant" is responsible for "Laser cutter introduction"
- **WHEN** "jdoe" registers
- **THEN** "jdoe" receives a confirmation and "assistant" receives a notice naming "jdoe"

#### Scenario: Event moved
- **GIVEN** "jdoe" is registered for an event Monday 09:45–11:15
- **WHEN** an authorized user tries to move the event to Tuesday 09:45–11:15
- **THEN** "jdoe" receives no email

### Requirement: Registration reminder
The system SHALL send a reminder to each registered participant with "send reminder" on, with the lead time `Bookings:ReminderLeadMinutes`, under the same rules as booking reminders (see booking-emails, "Booking reminder").

#### Scenario: Reminder the day before
- **GIVEN** lead time 1440 and "jdoe" registered Monday 09:00 for an event Tuesday 13:00
- **WHEN** it is Monday 13:00
- **THEN** "jdoe" receives a reminder for the event

### Requirement: Registration email language and links
Registration emails SHALL be rendered in the recipient's language (see account-language, "Email language"). For participants without a preferred language, emails to them SHALL use the stored language of the registration, falling back to English. Links SHALL use `App:PublicUrl`.

#### Scenario: German participant
- **GIVEN** "jdoe" has no preferred language
- **AND** "jdoe" registered with German UI
- **WHEN** the reminder is sent
- **THEN** the reminder is German

#### Scenario: Notice in the language of the responsible user
- **GIVEN** "assistant" is responsible for "Laser cutter introduction" and has the preferred language English
- **AND** the UI language is German
- **WHEN** "jdoe" registers
- **THEN** the notice to "assistant" is English

### Requirement: Event log entries for registrations
The system SHALL record "registration created", "registration cancelled" (own cancellation or removal, with acting user and reason) and "participant completed" with the participant, the event name and the period.

#### Scenario: Log a removal
- **WHEN** "assistant" removes "jdoe" from "Laser cutter introduction"
- **THEN** the event log contains "registration cancelled" naming "assistant", "jdoe" and "Laser cutter introduction"

### Requirement: Registrations of deleted accounts
Deleting an account SHALL delete its registrations for events that have not started, freeing their places. Registrations for started or past events SHALL be deleted with "delete owned data" and otherwise kept anonymized: without user, answers and cancellation reason, showing "deleted user". Cancellations, removals, completions and payment marks made by a deleted account SHALL remain without user.

#### Scenario: Participant deleted
- **GIVEN** "jdoe" is registered for an upcoming event with 5 places and 5 registrations
- **WHEN** the account "jdoe" is deleted
- **THEN** the event has 4 registrations and one free place

#### Scenario: Participant of a past event deleted
- **GIVEN** "jdoe" completed an event last month
- **WHEN** the account "jdoe" is deleted and owned data is kept
- **THEN** the event lists a completed registration of "deleted user" without answers
