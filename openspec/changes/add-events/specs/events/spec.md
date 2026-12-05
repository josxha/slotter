## Purpose

Events such as introductions to a machine or workshops: their data, how they occupy resources, and how they are changed, cancelled and deleted.

## ADDED Requirements

### Requirement: Event data
An event SHALL have a name (required, at most 200 characters after trimming), an optional description (at most 4000 characters), a start and an end (local wall-clock times, start inclusive, end exclusive, end after start), an optional number of places (1–999), a responsible user, zero or more resources, each at most once, a status "scheduled" or "cancelled", the creating user and the time of creation.

#### Scenario: Create an introduction
- **WHEN** an authorized user saves "Laser cutter introduction" Monday 09:45–11:15 with 5 places, responsible "assistant" and resource "Laser cutter"
- **THEN** a scheduled event exists with these values

#### Scenario: End before start
- **WHEN** an event is saved from Monday 11:15 to Monday 09:45
- **THEN** the save is rejected with a message at the end

#### Scenario: Missing name
- **WHEN** an event is saved with an empty name
- **THEN** the save is rejected with a message at the name

### Requirement: Times are free to the minute
Start and end of an event SHALL be any minute. They SHALL NOT be bound to the slots, opening hours or minimum durations of its resources.

#### Scenario: Odd times
- **GIVEN** "Laser cutter" has 30-minute slots and opens at 12:00
- **WHEN** an authorized user saves an event for "Laser cutter" Monday 09:45–11:15
- **THEN** the event is saved with Monday 09:45–11:15

### Requirement: Responsible user
The responsible user SHALL be an active account. It SHALL default to the creating user.

#### Scenario: Deactivated account
- **GIVEN** the account "ben" is deactivated
- **WHEN** an event is saved with responsible "ben"
- **THEN** the save is rejected with a message at the responsible user

### Requirement: Occupied instances
Each resource of an event SHALL have a number of occupied instances, "all" (default) or 1–99, at most the instances of the resource. A scheduled event SHALL occupy them from start to end like a blocked time whose reason is the event name (see blocked-times): bookings cannot use them, the booking page shows the event name, and the event is not a booking and does not count as usage.

#### Scenario: Book during an event
- **GIVEN** a scheduled event "Laser cutter introduction" occupies "Laser cutter" Monday 09:45–11:15
- **WHEN** "jdoe" books "Laser cutter" Monday 10:00–11:00
- **THEN** the booking is rejected with "Laser cutter is blocked Monday 09:45–11:15: Laser cutter introduction"

#### Scenario: Two of four printers
- **GIVEN** "Prusa MK4" with 4 instances and an event occupying 2 instances Monday 14:00–17:00
- **WHEN** "jdoe" books "Prusa MK4" Monday 15:00–16:00 and nothing else is booked
- **THEN** the booking is saved

### Requirement: Resources must be available
Saving an event SHALL be rejected if, at some moment, the occupied instances of a resource plus the instances blocked by blocked times and by other scheduled events exceed its instances. The message SHALL name the resource, the period and the reason of each blocking blocked time or the name of each blocking event. Bookings SHALL NOT cause this rejection.

#### Scenario: Machine out of order
- **GIVEN** "Laser cutter" is blocked Monday 08:00–18:00 with reason "Out of order"
- **WHEN** an event for "Laser cutter" Monday 09:45–11:15 is saved
- **THEN** the save is rejected with "Laser cutter is blocked Monday 08:00–18:00: Out of order"

#### Scenario: Second event at the same time
- **GIVEN** an event "Workshop A" occupies "Laser cutter" Monday 09:00–12:00
- **WHEN** an event "Workshop B" for "Laser cutter" Monday 11:00–13:00 is saved
- **THEN** the save is rejected naming "Workshop A"

### Requirement: Conflicting bookings of an event
When an event is created or changed, the bookings that conflict with its occupied instances SHALL be listed and handled as for blocked times (see blocked-times): keep or cancel per booking, default keep, nothing saved before the choice is confirmed, cancelled bookings get the cancellation email naming the event.

#### Scenario: Booking in the period
- **GIVEN** "jdoe" has booked "Laser cutter" Monday 10:00–11:00
- **WHEN** an authorized user saves an event for "Laser cutter" Monday 09:45–11:15 and chooses cancel
- **THEN** the event is saved, the booking is cancelled and "jdoe" gets the cancellation email naming "Laser cutter introduction"

### Requirement: Change an event
An authorized user SHALL change every field of a scheduled event until its end. A change SHALL be checked like a new event, excluding the event itself, and SHALL list only the bookings that conflict because of it. A change SHALL be saved only if the event was not changed or cancelled since the user opened it.

#### Scenario: Move an event
- **GIVEN** an event Monday 09:45–11:15 for "Laser cutter"
- **WHEN** an authorized user moves it to Tuesday 09:45–11:15
- **THEN** "Laser cutter" is free on Monday 09:45–11:15 and occupied on Tuesday

#### Scenario: Ended event
- **GIVEN** an event that ended yesterday
- **WHEN** an authorized user tries to change it
- **THEN** the change is rejected with "ended events cannot be changed"

#### Scenario: Changed in the meantime
- **GIVEN** two authorized users open the same event
- **WHEN** both save a change one after the other
- **THEN** the second change is rejected with "changed in the meantime"

### Requirement: Cancel an event
An authorized user SHALL cancel a scheduled event before its end with a required reason (at most 500 characters). Cancelling SHALL set the status to "cancelled" with reason, time and acting user, and SHALL free its resources. A cancelled event SHALL NOT be changed or cancelled again.

#### Scenario: Cancel an introduction
- **GIVEN** a scheduled event occupying "Laser cutter" Monday 09:45–11:15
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
The responsible user SHALL get an email when another user creates an event with them as responsible or changes the responsible user to them, and when another user cancels their event. The email SHALL contain name, period, resources, the acting user and, on cancellation, the reason. A failed delivery SHALL NOT undo the operation.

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
The system SHALL record "event created", "event changed", "event cancelled" and "event deleted" with the acting user, the event name, the period and the resource names. Changes SHALL list the old and new values of changed fields; cancellations SHALL include the reason.

#### Scenario: Log a cancellation
- **WHEN** "assistant" cancels "Laser cutter introduction" with reason "Trainer ill"
- **THEN** the event log contains "event cancelled" naming "assistant", "Laser cutter introduction" and "Trainer ill"

### Requirement: Events of deleted resources and accounts
Deleting a resource SHALL remove it from all events, recorded as "event changed"; the events SHALL remain. Deleting an account SHALL keep events it is responsible for or created; they SHALL show "deleted user".

#### Scenario: Resource deleted
- **GIVEN** an event for "Old printer" and "Laser cutter"
- **WHEN** "Old printer" is deleted
- **THEN** the event remains with "Laser cutter" only

#### Scenario: Responsible account deleted
- **GIVEN** "ben" is responsible for an event
- **WHEN** the account "ben" is deleted
- **THEN** the event remains and shows "deleted user" as responsible
