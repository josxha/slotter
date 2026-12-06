# blocked-times Specification

## Purpose

Blocked times make resources unavailable for a period, for example while a machine is broken or in maintenance, and decide what happens to bookings in that period.

## Requirements

### Requirement: Blocked time data
A blocked time SHALL have one or more resources, each at most once, a start, an optional end (local wall-clock times, start inclusive, end exclusive; no end = until further notice), a number of blocked instances ("all" or 1–99), a reason (required, at most 200 characters after trimming), the creating user and the time of creation. The end SHALL be after the start.

#### Scenario: Create a blocked time
- **WHEN** an authorized user saves "Laser cutter" from Monday 08:00 to Friday 18:00 with reason "Out of order"
- **THEN** a blocked time exists for "Laser cutter" with that interval, all instances and reason "Out of order"

#### Scenario: Until further notice
- **WHEN** an authorized user saves "Prusa MK4" from Monday 08:00 without end with reason "Broken nozzle"
- **THEN** "Prusa MK4" is blocked from Monday 08:00 on without end

#### Scenario: End before start
- **WHEN** a blocked time is saved from Monday 10:00 to Monday 09:00
- **THEN** the save is rejected with a message at the end

#### Scenario: Missing reason
- **WHEN** a blocked time is saved with an empty reason
- **THEN** the save is rejected with a message at the reason

### Requirement: Blocked times are not bookings
A blocked time SHALL NOT be a booking: it SHALL NOT appear in booking lists, have a price, a user it is for, booking emails or reminders, and SHALL NOT count as usage of a resource.

#### Scenario: Event block
- **GIVEN** "Laser cutter" is blocked Monday 14:00–17:00 with reason "Workshop"
- **WHEN** an authorized user opens all bookings
- **THEN** no booking for "Laser cutter" Monday 14:00–17:00 is listed

### Requirement: Blocked instances
A blocked time with "all" SHALL block every instance of each of its resources. A number n SHALL block n instances of each resource, at most all of them. Blocked times SHALL NOT be bound to slots, opening hours or a minimum duration.

#### Scenario: One of two printers blocked
- **GIVEN** "Prusa MK4" with 2 instances and a blocked time with 1 instance Monday 08:00–18:00
- **WHEN** "jdoe" books it Monday 13:00–14:00 and nothing else is booked
- **THEN** the booking is saved

#### Scenario: Number above instances
- **GIVEN** "Laser cutter" with 1 instance
- **WHEN** a blocked time with 3 instances is saved for it
- **THEN** the one instance is blocked

### Requirement: Blocked times overlap
Blocked times of the same resource MAY overlap. At every moment the blocked instances of a resource SHALL be the sum over its blocked times, at most all instances.

#### Scenario: Two partial blocks
- **GIVEN** "Prusa MK4" with 2 instances and two blocked times with 1 instance each, both Monday 08:00–18:00
- **WHEN** "jdoe" books it Monday 13:00–14:00
- **THEN** the booking is rejected

### Requirement: Conflicting bookings
When a blocked time is created or changed, the system SHALL determine the bookings that are not cancelled, have not ended and, together with the blocked instances, exceed the instances of a resource at some moment. It SHALL list them with user, resources and interval. The user SHALL choose per booking to keep or cancel it; the default SHALL be keep. Nothing SHALL be saved before this choice is confirmed.

#### Scenario: Booking in the period
- **GIVEN** "jdoe" has booked "Laser cutter" Wednesday 13:00–14:00
- **WHEN** an authorized user saves a blocked time for "Laser cutter" Monday–Friday
- **THEN** the booking of "jdoe" is listed and the blocked time is saved only after confirmation

#### Scenario: Free instance left
- **GIVEN** "Prusa MK4" with 2 instances is booked once Wednesday 13:00–14:00
- **WHEN** a blocked time with 1 instance is saved for that day
- **THEN** no booking is listed

#### Scenario: No interval changes
- **GIVEN** the booking of "jdoe" is kept
- **WHEN** the blocked time is saved
- **THEN** the blocked time and the booking keep their intervals

### Requirement: Only new conflicts are listed
The conflicting bookings SHALL be only those that conflict because of the blocked time or its change. A booking that already exceeds the instances with the other blocked times alone, or with the stored version of a changed blocked time, SHALL NOT be listed again.

#### Scenario: Kept booking not listed again
- **GIVEN** the booking of "jdoe" was kept for a blocked time
- **WHEN** an authorized user changes only the reason of that blocked time, or saves another blocked time over the same booking
- **THEN** no booking is listed and the change is saved

### Requirement: Cancel conflicting bookings
Bookings chosen for cancellation SHALL be cancelled by the acting user when the blocked time is saved, regardless of cancellation deadlines, with the same effects as any cancellation (history, event, email). Saving the blocked time and cancelling SHALL succeed or fail together. If the conflicting bookings changed since they were listed, nothing SHALL be saved and the list SHALL be shown again.

#### Scenario: Cancel a booking
- **GIVEN** the booking of "jdoe" is listed
- **WHEN** the user chooses cancel and confirms
- **THEN** the blocked time is saved, the booking is cancelled by the acting user and "jdoe" gets the cancellation email

#### Scenario: New booking meanwhile
- **GIVEN** the list was shown with one booking
- **WHEN** "anna" books the resource in the period before the user confirms
- **THEN** nothing is saved and the list now contains both bookings

### Requirement: Kept bookings remain valid
A kept booking SHALL remain unchanged and valid. A change that keeps its interval and resources SHALL NOT be rejected because of blocked times; a change of interval or resources SHALL be checked against blocked times like a new booking.

#### Scenario: Note of a kept booking
- **GIVEN** a kept booking of "jdoe" Wednesday 13:00–14:00 inside a blocked time
- **WHEN** "assistant" changes only its note
- **THEN** the change is saved

#### Scenario: Move a kept booking
- **GIVEN** the same booking
- **WHEN** "assistant" moves it to Wednesday 15:00–16:00, still inside the blocked time
- **THEN** the change is rejected with the blocked-time conflict

### Requirement: Booking over a blocked time
Creating or changing a booking SHALL be rejected if a resource has no free instance at some moment because of blocked times and bookings. This SHALL apply to all users, including holders of `Administrator`. The message SHALL name the resource, the period and the reason of the blocked time.

#### Scenario: Book a blocked resource
- **GIVEN** "Laser cutter" is blocked Monday 08:00–Friday 18:00 with reason "Out of order"
- **WHEN** "jdoe" books it Wednesday 13:00–14:00
- **THEN** the booking is rejected with "Laser cutter is blocked Monday 08:00–Friday 18:00: Out of order"

#### Scenario: Administrator
- **WHEN** an administrator books "Laser cutter" for "jdoe" Wednesday 13:00–14:00
- **THEN** the booking is rejected

### Requirement: Change, end and delete a blocked time
An authorized user SHALL change every field of a blocked time; a change SHALL list the bookings that conflict because of it (see "Conflicting bookings"). "End now" SHALL set the end of a running blocked time to the current local time; a blocked time that starts at or after the current time is not running. Deleting SHALL remove the blocked time after confirmation. Ended blocked times SHALL remain until deleted.

#### Scenario: Machine repaired
- **GIVEN** "Prusa MK4" is blocked since Monday 08:00 without end
- **WHEN** an authorized user chooses "end now" Wednesday 10:15
- **THEN** the blocked time ends Wednesday 10:15 and "Prusa MK4" is bookable from then on

#### Scenario: Extend into a booking
- **GIVEN** a blocked time Monday–Wednesday and a booking of "anna" Thursday 10:00–11:00 on the same resource
- **WHEN** the end is changed to Friday
- **THEN** the booking of "anna" is listed as conflicting

### Requirement: Blocked time events
The system SHALL record "blocked time created", "blocked time changed" and "blocked time deleted" with the acting user, the resource names, the interval and the reason. Changes SHALL list the old and new values of changed fields.

#### Scenario: Log creation
- **WHEN** "assistant" blocks "Laser cutter" with reason "Out of order"
- **THEN** the event log contains "blocked time created" naming "assistant", "Laser cutter" and "Out of order"

### Requirement: Blocked times of deleted resources and accounts
Deleting a resource SHALL remove it from all blocked times and delete blocked times without resources left, recorded as "blocked time changed" or "blocked time deleted". Deleting an account SHALL keep its blocked times; they SHALL show "deleted user" as creator.

#### Scenario: Last resource deleted
- **GIVEN** a blocked time for "Old printer" only
- **WHEN** "Old printer" is deleted
- **THEN** the blocked time no longer exists

#### Scenario: Creator deleted
- **GIVEN** "ben" created a blocked time
- **WHEN** the account "ben" is deleted
- **THEN** the blocked time remains and shows "deleted user"

### Requirement: Blocked times of events
A scheduled event SHALL have one blocked time per blocked resource with the event's period, occupied instances and the event name as reason (see events). These blocked times SHALL be created, changed and removed only together with their event, and SHALL NOT be recorded as blocked time events. Changing, ending or deleting them as blocked times SHALL be rejected.

#### Scenario: Edit an event's blocked time
- **GIVEN** the event "Laser cutter introduction" occupies "Laser cutter"
- **WHEN** an authorized user tries to change its blocked time through the blocked time functions
- **THEN** the change is rejected with "this blocked time belongs to an event"

#### Scenario: Event cancelled
- **GIVEN** the same event
- **WHEN** the event is cancelled
- **THEN** its blocked time no longer exists and no "blocked time deleted" entry is recorded
