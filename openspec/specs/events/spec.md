# events Specification

## Purpose

Events such as introductions to a machine or workshops: their data, how they occupy resources, and how they are changed, cancelled and deleted.

## Requirements

### Requirement: Event data
An event SHALL have a name (required, at most 200 characters after trimming), an optional description (at most 4000 characters), a start and an end (local wall-clock times, start inclusive, end exclusive, end after start), an optional number of places (1–999), an optional fee per participant (≥ 0, at most 2 decimals; empty = free), a responsible user, zero or more resources, each at most once, a status "scheduled" or "cancelled", the creating user and the time of creation.

#### Scenario: Create an introduction
- **WHEN** an authorized user saves "Laser cutter introduction" Monday 09:45–11:15 with 5 places, responsible "assistant" and using "Laser cutter"
- **THEN** a scheduled event exists with these values

#### Scenario: End before start
- **WHEN** an event is saved from Monday 11:15 to Monday 09:45
- **THEN** the save is rejected with a message at the end

#### Scenario: Missing name
- **WHEN** an event is saved with an empty name
- **THEN** the save is rejected with a message at the name

### Requirement: No start in the past
The start of an event SHALL NOT lie in the past when the event is created.

#### Scenario: Start in the past
- **GIVEN** it is Monday 10:00
- **WHEN** an event is saved from Monday 09:30 to Monday 12:00
- **THEN** the save is rejected with a message at the start

#### Scenario: Running event changed
- **GIVEN** it is Monday 10:00 and an event runs Monday 09:00–12:00
- **WHEN** its places are changed to 12
- **THEN** the change is saved

### Requirement: Times are free to the minute
Start and end of an event SHALL be any minute. They SHALL NOT be bound to the slots or minimum durations of its resources.

#### Scenario: Odd times
- **GIVEN** "Laser cutter" has 30-minute slots and is open Monday 08:00–20:00 for the responsible user
- **WHEN** an authorized user saves an event using "Laser cutter" Monday 09:45–11:15
- **THEN** the event is saved with Monday 09:45–11:15

### Requirement: Responsible user
The responsible user SHALL be an active account. It SHALL default to the creating user. Changing the responsible user SHALL NOT change the event's bookings.

#### Scenario: Deactivated account
- **GIVEN** the account "ben" is deactivated
- **WHEN** an event is saved with responsible "ben"
- **THEN** the save is rejected with a message at the responsible user

### Requirement: Used and blocked resources
An event SHALL use resources (the event works with them) and block resources (they cannot be used meanwhile), each resource at most once per kind, with a number of instances, "all" (default) or 1–99, at most the instances of the resource. A resource used and blocked SHALL have a number in both, together at most its instances. A scheduled event SHALL occupy these instances from start to end.

#### Scenario: Use the lasers, block the printer
- **WHEN** an authorized user saves an event using all instances of "Laser cutter" and blocking 1 of 2 instances of "Prusa MK4"
- **THEN** the event shows "Laser cutter" as used and "Prusa MK4" as blocked with 1 of 2 instances

#### Scenario: Use one printer and block another
- **GIVEN** "Prusa MK4" with 4 instances
- **WHEN** an authorized user saves an event using 1 instance of "Prusa MK4" and blocking 1 instance of "Prusa MK4"
- **THEN** the event shows "Prusa MK4" as used with 1 of 4 instances and as blocked with 1 of 4 instances

#### Scenario: Used and blocked instances exceed the resource
- **GIVEN** "Prusa MK4" with 4 instances
- **WHEN** an authorized user saves an event using 3 instances of "Prusa MK4" and blocking 2 instances of "Prusa MK4"
- **THEN** the save is rejected with "Prusa MK4: used and blocked instances together exceed its 4 instances."

#### Scenario: All instances used and some blocked
- **GIVEN** "Prusa MK4" with 4 instances
- **WHEN** an authorized user saves an event using all instances of "Prusa MK4" and blocking 1 instance of "Prusa MK4"
- **THEN** the save is rejected with "Prusa MK4: used and blocked instances together exceed its 4 instances."

#### Scenario: Book during an event
- **GIVEN** a scheduled event uses all instances of "Laser cutter" Monday 09:45–11:15
- **WHEN** "jdoe" books "Laser cutter" Monday 10:00–11:00
- **THEN** the booking is rejected with the conflict naming the event

### Requirement: Used resources are bookings
For each used instance the system SHALL keep a booking of that resource for the event, without a user, made by the acting user, with the event period (see bookings, "Bookings of events"). Used resources SHALL count as usage like other bookings. Saving SHALL be rejected if the responsible user may not book a used resource for the event period (see bookings, "Bookings of events").

#### Scenario: Two of four printers used
- **GIVEN** "Prusa MK4" with 4 instances
- **WHEN** an event using 2 instances Monday 14:00–17:00 with responsible "assistant" is saved
- **THEN** two bookings of "Prusa MK4" Monday 14:00–17:00 exist, each showing the event and no user

### Requirement: Blocked resources are blocks
For each blocked resource the system SHALL keep a block with the event period, the blocked instances and the event name as reason (see blocks, "Blocks of events"). Blocked resources SHALL NOT count as usage.

#### Scenario: Printer blocked during a workshop
- **GIVEN** an event "3D printing workshop" blocks all instances of "Prusa MK4" Monday 14:00–17:00
- **WHEN** "jdoe" books "Prusa MK4" Monday 15:00–16:00
- **THEN** the booking is rejected with "Prusa MK4 is blocked Monday 14:00–17:00: 3D printing workshop"

### Requirement: Resources must be available
Saving an event SHALL be rejected if, at some moment, the instances it uses or blocks of a resource plus the instances blocked by blocks and occupied by other scheduled events exceed its instances. The message SHALL name the resource and each blocking block (period and reason) or event (name). Other bookings SHALL NOT cause this rejection.

#### Scenario: Machine out of order
- **GIVEN** "Laser cutter" is blocked Monday 08:00–18:00 with reason "Out of order"
- **WHEN** an event using "Laser cutter" Monday 09:45–11:15 is saved
- **THEN** the save is rejected with "Laser cutter is blocked Monday 08:00–18:00: Out of order"

#### Scenario: Second event at the same time
- **GIVEN** an event "Workshop A" uses "Laser cutter" Monday 09:00–12:00
- **WHEN** an event "Workshop B" blocking "Laser cutter" Monday 11:00–13:00 is saved
- **THEN** the save is rejected naming "Workshop A"

### Requirement: Conflicting bookings of an event
When an event is created or changed, the system SHALL list the other bookings that are not cancelled, have not ended and, together with the event's used or blocked instances and all blocks, exceed the instances of a resource at some moment. The user SHALL choose per booking to keep or cancel it; the default SHALL be keep. Nothing SHALL be saved before this choice is confirmed. A kept booking SHALL remain valid.

#### Scenario: Booking in the period
- **GIVEN** "jdoe" has booked "Laser cutter" Monday 10:00–11:00
- **WHEN** an authorized user saves an event using "Laser cutter" Monday 09:45–11:15 and chooses cancel
- **THEN** the event is saved, the booking is cancelled and "jdoe" gets the cancellation email naming "Laser cutter introduction"

### Requirement: Change an event
An authorized user SHALL change every field of a scheduled event except start and end until its end. A change of start or end SHALL be rejected. A change SHALL be checked like a new event, excluding the event itself, and SHALL list only the bookings that conflict because of it. A change SHALL be saved only if the event was not changed or cancelled since the user opened it.

#### Scenario: Move an event
- **GIVEN** an event Monday 09:45–11:15 for "Laser cutter"
- **WHEN** an authorized user tries to move it to Tuesday 09:45–11:15
- **THEN** the change is rejected and the event keeps its date

#### Scenario: Change the end
- **GIVEN** an event Monday 09:45–11:15
- **WHEN** an authorized user tries to change its end to 12:00
- **THEN** the change is rejected and the event keeps its date

#### Scenario: Ended event
- **GIVEN** an event that ended yesterday
- **WHEN** an authorized user tries to change it
- **THEN** the change is rejected with "ended events cannot be changed"

#### Scenario: Changed in the meantime
- **GIVEN** two authorized users open the same event
- **WHEN** both save a change one after the other
- **THEN** the second change is rejected with "changed in the meantime"

### Requirement: Cancel an event
An authorized user SHALL cancel a scheduled event before its end with a required reason (at most 500 characters). Cancelling SHALL set the status to "cancelled" with reason, time and acting user, SHALL cancel the event's bookings and SHALL remove its blocks. A cancelled event SHALL NOT be changed or cancelled again.

#### Scenario: Cancel an introduction
- **GIVEN** a scheduled event using "Laser cutter" Monday 09:45–11:15
- **WHEN** an authorized user cancels it with reason "Trainer ill"
- **THEN** the event shows "cancelled: Trainer ill" and "jdoe" can book "Laser cutter" Monday 10:00–11:00

#### Scenario: Missing reason
- **WHEN** an event is cancelled with an empty reason
- **THEN** the cancellation is rejected with a message at the reason

### Requirement: Delete an event
An authorized user SHALL delete a cancelled or ended event after confirmation. A scheduled event that has not ended SHALL be cancelled first.

#### Scenario: Delete an upcoming event
- **GIVEN** a scheduled event next Monday
- **WHEN** an authorized user tries to delete it
- **THEN** the deletion is rejected with "cancel the event first"

#### Scenario: Delete a cancelled event
- **GIVEN** a cancelled event
- **WHEN** an authorized user deletes it and confirms
- **THEN** the event no longer exists

### Requirement: Emails to the responsible user
The responsible user SHALL get an email when another user creates an event with them as responsible or changes the responsible user to them, and when another user cancels their event. The email SHALL contain name, period, resources, the acting user and, on cancellation, the reason. Its link SHALL open the event for recipients with "Manage events" and the bookings page otherwise. A failed delivery SHALL NOT undo the operation.

#### Scenario: Assigned by someone else
- **WHEN** "admin" creates an event with responsible "assistant"
- **THEN** "assistant" receives an email naming the event, the period and "admin"

#### Scenario: Own event
- **WHEN** "assistant" creates an event with responsible "assistant"
- **THEN** no email is sent

#### Scenario: Cancelled by someone else
- **WHEN** "admin" cancels the event of "assistant" with reason "Trainer ill"
- **THEN** "assistant" receives an email naming the event and "Trainer ill"

### Requirement: Event log entries for events
The system SHALL record "event created", "event changed", "event cancelled" and "event deleted" with the acting user, the event name, the period and the resource names. Changes SHALL list the old and new values of changed fields; for the description and the responsible user only the field name. Cancellations SHALL include the reason.

#### Scenario: Log a cancellation
- **WHEN** "assistant" cancels "Laser cutter introduction" with reason "Trainer ill"
- **THEN** the event log contains "event cancelled" naming "assistant", "Laser cutter introduction" and "Trainer ill"

#### Scenario: Log a new responsible user
- **WHEN** "admin" changes the responsible user from "assistant" to "jdoe"
- **THEN** the event log contains "event changed" listing "Responsible" without the user names

### Requirement: Events of deleted resources and accounts
Deleting a resource SHALL remove it from all events, recorded as "event changed"; the events SHALL remain. Deleting an account SHALL keep events it is responsible for or created, and their bookings, regardless of "delete owned data"; the events SHALL show "deleted user". The event history SHALL show "deleted user" for that account as responsible user and keep no name of it.

#### Scenario: Resource deleted
- **GIVEN** an event for "Old printer" and "Laser cutter"
- **WHEN** "Old printer" is deleted
- **THEN** the event remains with "Laser cutter" only

#### Scenario: Responsible account deleted
- **GIVEN** "ben" is responsible for an event
- **WHEN** the account "ben" is deleted
- **THEN** the event remains and shows "deleted user" as responsible

#### Scenario: Responsible user in history
- **GIVEN** the history of an event has a change of the responsible user from "ben" to "jdoe"
- **WHEN** the account "ben" is deleted
- **THEN** the history entry shows the change from "deleted user" to "jdoe"

### Requirement: Event history
Each event SHALL keep a history entry when it is created, changed or cancelled. Deleting a resource SHALL add a changed entry to every event listing it, also to cancelled and ended ones. An entry SHALL store the time, the acting user and, for changes, the old and new value of each changed field (name, places, fee, budget, responsible user, resources, description, registration settings, questions). A cancelled entry SHALL store the reason. A save that changes no field SHALL NOT add an entry.

#### Scenario: Event renamed
- **GIVEN** the event "Laser cutter introduction" created by "assistant"
- **WHEN** "admin" renames it to "Laser cutter basics"
- **THEN** the event has a history entry "changed" by "admin" with field name, old value "Laser cutter introduction" and new value "Laser cutter basics", after the entry "created" by "assistant"

#### Scenario: Event moved
- **GIVEN** the event "Laser cutter introduction" Monday 09:45–11:15
- **WHEN** "admin" tries to move it to Tuesday 09:45–11:15
- **THEN** no history entry is added

#### Scenario: Event cancelled
- **WHEN** "assistant" cancels the event with reason "Trainer ill"
- **THEN** the event has a history entry "cancelled" by "assistant" with reason "Trainer ill"

#### Scenario: Resource deleted
- **GIVEN** the event uses "Laser cutter" and blocks "Prusa MK4"
- **WHEN** "admin" deletes "Prusa MK4"
- **THEN** the event has a history entry "changed" by "admin" with field resources, old value both resources and new value "Laser cutter"

#### Scenario: Question added
- **WHEN** "assistant" adds the required checkbox question "I passed the online quiz"
- **THEN** the event has a history entry "changed" with field questions and the new line "I passed the online quiz (checkbox, required)"

#### Scenario: Budget changed
- **GIVEN** the event is on "Drone prototype"
- **WHEN** "admin" removes the budget
- **THEN** the event has a history entry "changed" by "admin" with field budget, old value "Drone prototype" and no new value

#### Scenario: Saved without changes
- **WHEN** the user saves the event form without changing a field
- **THEN** no history entry is added

### Requirement: Event history retention and access
History entries SHALL NOT be edited or deleted except together with the event. When the acting user's account is deleted, the entry SHALL remain without user. Only users with "Manage events" SHALL read the history.

#### Scenario: Actor deleted
- **GIVEN** the event has a history entry "changed" by "admin"
- **WHEN** the account "admin" is deleted
- **THEN** the entry remains without user

#### Scenario: Without permission
- **WHEN** a user without "Manage events" requests the history of an event
- **THEN** nothing is returned

### Requirement: Cancel conflicting bookings of an event
Bookings chosen for cancellation SHALL be cancelled by the acting user when the event is saved, regardless of cancellation deadlines, with the same effects as any cancellation (history, event, email naming the event). Saving the event and cancelling SHALL succeed or fail together. If the conflicting bookings changed since they were listed, nothing SHALL be saved and the list SHALL be shown again.

#### Scenario: New booking before confirming
- **GIVEN** the list was shown with one booking
- **WHEN** "anna" books the resource in the event's period before the user confirms
- **THEN** nothing is saved and the list now contains both bookings

### Requirement: Event budget
An event SHALL have an optional budget (see budgets, "Events on a budget").

#### Scenario: Event saved with a budget
- **GIVEN** "assistant" is a member of "Drone prototype"
- **WHEN** an event with responsible "assistant" is saved on "Drone prototype"
- **THEN** the event is on "Drone prototype"
