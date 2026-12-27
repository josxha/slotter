# event-minimum-participants Specification

## Purpose

Lets staff set a minimum number of participants for an event with registration, so that the event is cancelled automatically and everyone is informed in time when too few users registered.

## Requirements

### Requirement: Minimum participants setting
An event with registration on SHALL have an optional minimum number of participants (1 to one less than the places; up to 998 without places). With a minimum it SHALL have a deadline: an amount (1–999) with a unit "minutes", "hours" or "days" before the start. A minimum without deadline, not below the places or with registration off SHALL be rejected.

#### Scenario: Workshop with a minimum
- **WHEN** an authorized user saves "3D printing workshop" with registration on, 10 places, minimum 4 and deadline 2 days
- **THEN** the event has minimum 4 and deadline 2 days before the start

#### Scenario: Minimum equal to the places
- **WHEN** an event is saved with 5 places and minimum 5
- **THEN** the save is rejected with a message at the minimum

#### Scenario: Places reduced to the minimum
- **GIVEN** an event with 10 places and minimum 4
- **WHEN** an authorized user saves it with 4 places
- **THEN** the save is rejected with a message at the minimum

#### Scenario: Minimum without deadline
- **WHEN** an event is saved with minimum 4 and no deadline
- **THEN** the save is rejected with a message at the deadline

### Requirement: Deadline not in the past
Saving an event SHALL be rejected if it sets or changes the minimum or the deadline and the resulting deadline lies in the past. Removing the minimum SHALL always be allowed.

#### Scenario: Deadline already passed
- **GIVEN** it is Monday 10:00
- **WHEN** an event Tuesday 09:00 is saved with minimum 4 and deadline 2 days
- **THEN** the save is rejected with a message at the deadline

#### Scenario: Other change after the deadline
- **GIVEN** an event with minimum 4 whose deadline has passed with 5 registered participants
- **WHEN** an authorized user renames the event
- **THEN** the change is saved

### Requirement: Automatic cancellation
Within a minute after the deadline, a scheduled event that has not started and has fewer registered participants than its minimum SHALL be cancelled like a manual cancellation (see events, "Cancel an event"; event-registration, "Registrations of cancelled and deleted events"; event-waiting-list, "End of waiting-list entries"), without an acting user and with the reason "Minimum number of participants not reached".

#### Scenario: Too few participants
- **GIVEN** "3D printing workshop" uses "Prusa MK4" with minimum 4, deadline 2 days and 3 registered participants
- **WHEN** the deadline is reached
- **THEN** the event shows "cancelled: Minimum number of participants not reached" and "jdoe" can book "Prusa MK4" in its period

#### Scenario: Participants notified
- **GIVEN** "jdoe" is registered for "3D printing workshop" with minimum 4 and 3 registered participants
- **WHEN** the deadline is reached
- **THEN** "jdoe" receives an email with "Minimum number of participants not reached"

### Requirement: Minimum reached
An event that has at least its minimum of registered participants at the deadline SHALL NOT be cancelled automatically, also when registrations are cancelled later. Waiting-list entries SHALL NOT count as participants.

#### Scenario: Enough participants
- **GIVEN** "3D printing workshop" with minimum 4 and 4 registered participants
- **WHEN** the deadline is reached
- **THEN** the event stays scheduled

#### Scenario: Cancellation after the deadline
- **GIVEN** the deadline of "3D printing workshop" with minimum 4 passed with 4 registered participants
- **WHEN** "jdoe" cancels the registration
- **THEN** the event stays scheduled

### Requirement: Automatic cancellation records
The responsible user SHALL get the cancellation email (see events, "Emails to the responsible user") with the reason. The event history SHALL get a "cancelled" entry and the event log an "event cancelled" entry, both without acting user, marked as automatic. The reason SHALL be shown in the language of each reader.

#### Scenario: Responsible user notified
- **GIVEN** "assistant" is responsible for "3D printing workshop" with minimum 4 and 3 registered participants
- **WHEN** the deadline is reached
- **THEN** "assistant" receives an email naming the event and "Minimum number of participants not reached"

#### Scenario: Logged as automatic
- **GIVEN** "3D printing workshop" with minimum 4 and 3 registered participants
- **WHEN** the deadline is reached
- **THEN** the event log contains "event cancelled" for "3D printing workshop" marked as automatic
