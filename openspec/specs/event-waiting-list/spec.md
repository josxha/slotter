# event-waiting-list Specification

## Purpose

Waiting lists of full events: joining, order, automatic registration when places become free, and the end of entries.

## Requirements

### Requirement: Join the waiting list
A signed-in user SHALL join the waiting list of an event if the only reason they may not register (see event-registration, "Who may register") is that no place is left and they are not on its waiting list. Joining SHALL store the user, the time and the language of the request, with status "waiting"; it SHALL NOT ask the registration questions or take a payment. Every scheduled event with places SHALL have a waiting list.

#### Scenario: Join a full event
- **GIVEN** an event with 5 places and 5 registrations
- **WHEN** "jdoe" joins the waiting list
- **THEN** "jdoe" is on the waiting list

#### Scenario: Place left
- **GIVEN** an event with 5 places and 4 registrations
- **WHEN** "jdoe" tries to join the waiting list
- **THEN** the request is rejected with "places left"

#### Scenario: Questions on the waiting list
- **GIVEN** a full event with the required checkbox question "I passed the online quiz"
- **WHEN** "jdoe" joins the waiting list
- **THEN** "jdoe" is on the waiting list without answering the question

### Requirement: Leave the waiting list
A user SHALL leave the waiting list of an event at any time before its start. The entry SHALL end with time and acting user. The user SHALL be able to join again while the conditions of "Join the waiting list" hold.

#### Scenario: Leave and the next moves up
- **GIVEN** "anna" and "jdoe" are on the waiting list of a full event
- **WHEN** "anna" leaves the waiting list
- **THEN** only "jdoe" is on the waiting list

### Requirement: End of waiting-list entries
Remaining entries SHALL end with a reason when the event starts ("registration closed"), when registration is turned off ("registration closed") and when the event is cancelled (the cancellation reason); each user SHALL receive an email with the reason. Registering for the event SHALL end the user's entry without email. Deleting an event SHALL delete its entries.

#### Scenario: Event starts
- **GIVEN** "jdoe" is on the waiting list of an event Tuesday 13:00
- **WHEN** it is Tuesday 13:00
- **THEN** the entry of "jdoe" is ended and "jdoe" receives an email with "registration closed"

#### Scenario: Event cancelled
- **GIVEN** "jdoe" is on the waiting list
- **WHEN** the event is cancelled with reason "Trainer ill"
- **THEN** the entry of "jdoe" is ended and "jdoe" receives an email with "Trainer ill"

#### Scenario: Registered after a notice
- **GIVEN** "jdoe" is on the waiting list of a workshop and a place became free
- **WHEN** "jdoe" registers
- **THEN** "jdoe" is registered and not on the waiting list

### Requirement: Remove a waiting-list entry
A user with "Manage events" SHALL remove an entry from the waiting list before the start of the event, with an optional reason (at most 500 characters). The entry SHALL end with acting user and reason, and the user SHALL receive an email with the reason.

#### Scenario: Removed by staff
- **WHEN** "assistant" removes "jdoe" from the waiting list of "Laser cutter introduction" with reason "Quiz not passed"
- **THEN** "jdoe" is not on the waiting list and receives an email with "Quiz not passed"

### Requirement: Viewing the waiting list
Everyone who may view an event SHALL see the number of users on its waiting list. A user on the waiting list SHALL see that they will be notified. Only holders of "Manage events" SHALL see who is on the waiting list.

#### Scenario: Length of the waiting list
- **GIVEN** a full event with 3 users on the waiting list
- **WHEN** "anna" opens the event
- **THEN** "3 on the waiting list" is shown

### Requirement: Waiting-list emails
The user SHALL get an email when joining (name, period, link to the event page), when a place becomes free (see "Notice of free places"), when the entry ends and when removed (with reason). Emails SHALL use the recipient's language (see account-language), for users without one the stored language of the entry. A failed delivery SHALL NOT undo the operation.

#### Scenario: Confirmation of joining
- **WHEN** "jdoe" joins the waiting list of "Laser cutter introduction"
- **THEN** "jdoe" receives an email naming "Laser cutter introduction" with a link to its page

#### Scenario: Promotion in the language of the entry
- **GIVEN** "jdoe" has no preferred language
- **AND** "jdoe" joined the waiting list with German UI
- **WHEN** a participant cancels their registration with English UI
- **THEN** the email to "jdoe" is German

### Requirement: Event log entries for waiting lists
The system SHALL record "waiting list joined" and "waiting list left" (left, removed with acting user and reason, ended with reason, or registered) with the user, the event name and the period, and "waiting list notified" with the event name and the number of notified users.

#### Scenario: Log a promotion
- **GIVEN** "jdoe" and "anna" are on the waiting list of "Laser cutter introduction"
- **WHEN** a participant cancels their registration
- **THEN** the event log contains "waiting list notified" naming "Laser cutter introduction" and 2 users

### Requirement: Waiting-list entries of deleted accounts and old events
Deleting an account SHALL delete its waiting-list entries. Data cleanup of events (see data-cleanup) SHALL delete the waiting-list entries of the affected events in both modes.

#### Scenario: Waiting user deleted
- **GIVEN** "anna" and "jdoe" are on the waiting list
- **WHEN** the account "anna" is deleted
- **THEN** only "jdoe" is on the waiting list

### Requirement: Notice of free places
When a place of an event becomes free before its start, for any reason (a registration is cancelled, removed or expires, or the places are increased or removed), every user on its waiting list SHALL get one email within a minute that a place is free, with a link to the event page. Places freed within the same minute SHALL lead to one email. Deactivated accounts SHALL get none. The system SHALL NOT register anyone; users register as usual and whoever is saved first gets the place.

#### Scenario: Participant cancels
- **GIVEN** an event with 5 places, 5 registrations and "jdoe" and "anna" on the waiting list
- **WHEN** a participant cancels their registration
- **THEN** "jdoe" and "anna" receive an email that a place is free and both stay on the waiting list

#### Scenario: First to register gets the place
- **GIVEN** a workshop with 1 free place after a cancellation and "jdoe" and "anna" on the waiting list
- **WHEN** "anna" registers and then "jdoe" tries to register
- **THEN** "anna" is registered and "jdoe" gets "no places left" and stays on the waiting list

#### Scenario: Deactivated user not notified
- **GIVEN** a full event with "ben" and "jdoe" on the waiting list and the account of "ben" is deactivated
- **WHEN** a participant cancels their registration
- **THEN** only "jdoe" receives an email that a place is free
