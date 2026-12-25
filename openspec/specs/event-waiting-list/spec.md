# event-waiting-list Specification

## Purpose

Waiting lists of full events: joining, order, automatic registration when places become free, and the end of entries.

## Requirements

### Requirement: Join the waiting list
A signed-in user SHALL join the waiting list of an event if the only reason they may not register (see event-registration, "Who may register") is that no place is left and they are not on its waiting list. Joining SHALL answer the registration questions and store the same data as a registration (see event-registration, "Registration data"), with status "waiting". Every scheduled event with places SHALL have a waiting list.

#### Scenario: Join a full event
- **GIVEN** an event with 5 places and 5 registrations
- **WHEN** "jdoe" joins the waiting list
- **THEN** "jdoe" is on the waiting list at position 1

#### Scenario: Place left
- **GIVEN** an event with 5 places and 4 registrations
- **WHEN** "jdoe" tries to join the waiting list
- **THEN** the request is rejected with "places left"

#### Scenario: Questions on the waiting list
- **GIVEN** a full event with the required checkbox question "I passed the online quiz"
- **WHEN** "jdoe" joins the waiting list without checking it
- **THEN** the request is rejected with a message at the question

### Requirement: Waiting-list order
The waiting list SHALL be ordered by the time of joining. A user's position SHALL be 1 plus the number of entries that joined earlier. Leaving and joining again SHALL put the user at the end.

#### Scenario: Second on the list
- **GIVEN** a full event and "anna" joined its waiting list
- **WHEN** "jdoe" joins the waiting list
- **THEN** "jdoe" is on the waiting list at position 2

### Requirement: Leave the waiting list
A user SHALL leave the waiting list of an event at any time before its start. The entry SHALL end with time and acting user. The user SHALL be able to join again while the conditions of "Join the waiting list" hold.

#### Scenario: Leave and the next moves up
- **GIVEN** "anna" and "jdoe" are on the waiting list of a full event
- **WHEN** "anna" leaves the waiting list
- **THEN** "jdoe" is on the waiting list at position 1

### Requirement: Promotion to free places
When places become free before the start of an event, the system SHALL register the first waiting users in order, as many as places are free, in the same operation that frees them: a participant cancels or is removed, or the places are increased or removed. Places freed otherwise, e.g. by a deleted account, SHALL be filled within a minute. Entries of deactivated accounts SHALL be skipped and stay. A promoted registration SHALL keep the data stored when joining.

#### Scenario: Participant cancels
- **GIVEN** an event with 5 places, 5 registrations and "jdoe" first on the waiting list
- **WHEN** a participant cancels their registration
- **THEN** "jdoe" is registered and receives an email that a place became free

#### Scenario: More places
- **GIVEN** a full event with 5 places and "anna", "jdoe" and "ben" on the waiting list in this order
- **WHEN** an authorized user saves it with 7 places
- **THEN** "anna" and "jdoe" are registered and "ben" is on the waiting list at position 1

#### Scenario: Fee kept from joining
- **GIVEN** "jdoe" joined the waiting list of a workshop with fee 20.00
- **WHEN** an authorized user changes the fee to 25.00 and a place becomes free
- **THEN** the registration of "jdoe" shows 20.00

#### Scenario: Deactivated user skipped
- **GIVEN** a full event with "ben" and "jdoe" on the waiting list in this order and the account of "ben" is deactivated
- **WHEN** a participant cancels their registration
- **THEN** "jdoe" is registered and "ben" stays on the waiting list

### Requirement: Promotion never exceeds places
Promotions SHALL be serialized with registrations of the same event so that active registrations never exceed the places, also when a place becomes free while users register.

#### Scenario: Cancellation and registration at the same moment
- **GIVEN** an event with 5 places, 5 registrations and "jdoe" on the waiting list
- **WHEN** a participant cancels and "anna" registers at the same moment
- **THEN** the event has 5 registrations and at most one of "jdoe" and "anna" is registered

### Requirement: End of waiting-list entries
Remaining entries SHALL end with a reason when the event starts ("registration closed"), when registration is turned off ("registration closed") and when the event is cancelled (the cancellation reason). Each user SHALL receive an email with the reason. Deleting an event SHALL delete its entries.

#### Scenario: Event starts
- **GIVEN** "jdoe" is on the waiting list of an event Tuesday 13:00
- **WHEN** it is Tuesday 13:00
- **THEN** the entry of "jdoe" is ended and "jdoe" receives an email with "registration closed"

#### Scenario: Event cancelled
- **GIVEN** "jdoe" is on the waiting list
- **WHEN** the event is cancelled with reason "Trainer ill"
- **THEN** the entry of "jdoe" is ended and "jdoe" receives an email with "Trainer ill"

### Requirement: Remove a waiting-list entry
A user with "Manage events" SHALL remove an entry from the waiting list before the start of the event, with an optional reason (at most 500 characters). The entry SHALL end with acting user and reason, and the user SHALL receive an email with the reason.

#### Scenario: Removed by staff
- **WHEN** "assistant" removes "jdoe" from the waiting list of "Laser cutter introduction" with reason "Quiz not passed"
- **THEN** "jdoe" is not on the waiting list and receives an email with "Quiz not passed"

### Requirement: Viewing the waiting list
Everyone who may view an event SHALL see the number of users on its waiting list. A user on the waiting list SHALL see their position. Only holders of "Manage events" SHALL see who is on the waiting list.

#### Scenario: Length of the waiting list
- **GIVEN** a full event with 3 users on the waiting list
- **WHEN** "anna" opens the event
- **THEN** "3 on the waiting list" is shown

### Requirement: Waiting-list emails
The user SHALL get an email when joining (name, period, position, link to the event page), when promoted (like the registration confirmation, stating that a place became free), when the entry ends and when removed (with reason). The responsible user SHALL get the notice of a new registration when a user is promoted. Emails SHALL use the recipient's language (see account-language), for users without one the stored language of the entry. A failed delivery SHALL NOT undo the operation.

#### Scenario: Confirmation of joining
- **WHEN** "jdoe" joins the waiting list of "Laser cutter introduction"
- **THEN** "jdoe" receives an email with position 1

#### Scenario: Promotion in the language of the entry
- **GIVEN** "jdoe" has no preferred language
- **AND** "jdoe" joined the waiting list with German UI
- **WHEN** a participant cancels their registration with English UI
- **THEN** the email to "jdoe" is German

### Requirement: Waiting users and moved events
When the period of an event changes, each user on its waiting list SHALL get an email with the old and new period, like registered participants (see event-registration, "Registration emails").

#### Scenario: Event moved
- **GIVEN** "jdoe" is on the waiting list of an event Monday 09:45–11:15
- **WHEN** the event is moved to Tuesday 09:45–11:15
- **THEN** "jdoe" receives an email with both periods

### Requirement: Event log entries for waiting lists
The system SHALL record "waiting list joined" and "waiting list left" (left, removed with acting user and reason, or ended with reason) with the user, the event name and the period. A promotion SHALL be recorded as "registration created" marked as from the waiting list.

#### Scenario: Log a promotion
- **GIVEN** "jdoe" is first on the waiting list of "Laser cutter introduction"
- **WHEN** a participant cancels their registration
- **THEN** the event log contains "registration created" from the waiting list naming "jdoe" and "Laser cutter introduction"

### Requirement: Waiting-list entries of deleted accounts and old events
Deleting an account SHALL delete its waiting-list entries. Data cleanup of events (see data-cleanup) SHALL delete the waiting-list entries of the affected events in both modes.

#### Scenario: Waiting user deleted
- **GIVEN** "anna" and "jdoe" are on the waiting list in this order
- **WHEN** the account "anna" is deleted
- **THEN** "jdoe" is on the waiting list at position 1
