## MODIFIED Requirements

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
