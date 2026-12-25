## MODIFIED Requirements

### Requirement: Events overview for participants
`/events` SHALL list for every signed-in user the scheduled events that have not ended and that the user may view (see event-registration, "Viewing an event") apart from those only visible through "Manage events", sorted by start, with name, period, fee, free places, "registered" for own registrations and "waiting list" with position for own waiting-list entries. Filters: period from and to (default from today, open end) and a search text on name and description.

#### Scenario: Search an introduction
- **GIVEN** "Laser cutter introduction" and "3D printing workshop" are open for all signed-in users
- **WHEN** "jdoe" searches "laser"
- **THEN** only "Laser cutter introduction" is listed

#### Scenario: Restricted event hidden
- **GIVEN** "Advanced 3D printing" is restricted to "3D printing basics" and "jdoe" does not hold it
- **WHEN** "jdoe" opens `/events`
- **THEN** "Advanced 3D printing" is not listed

#### Scenario: Own waiting-list entry
- **GIVEN** "jdoe" is on the waiting list of "Laser cutter introduction" at position 2
- **WHEN** "jdoe" opens `/events`
- **THEN** "Laser cutter introduction" shows "waiting list" with position 2

### Requirement: Event page
`/events/{id}` SHALL show name, description, period, fee, free places and the registration state of the current user. If the user may register, it SHALL show the questions, the option "send reminder" and the button "Register"; if registered and not started, "Cancel registration" with confirmation. Holders of "Manage events" SHALL also get "Edit", "Copy", "Cancel event", the participant list, the waiting list and the history.

#### Scenario: Register from the event page
- **GIVEN** "Laser cutter introduction" has 2 free places
- **WHEN** "jdoe" opens it, checks the required question and selects "Register"
- **THEN** "jdoe" is shown as registered and the page shows 1 free place

#### Scenario: Full event
- **GIVEN** the event has no free place
- **WHEN** "anna" opens it
- **THEN** "Join waiting list" is shown instead of "Register" and "no places left" is shown

### Requirement: Participant list
The participant list SHALL show per registration the participant's name and email, registration time, answers, fee with paid mark and completion mark; cancelled registrations only with "show cancelled", with reason. It SHALL offer "remove" with an optional reason, "paid" for fees above 0 and, after the start, "completed". The waiting list SHALL show per entry the position, name, email, time of joining and answers, and offer "remove" with an optional reason.

#### Scenario: Mark completed
- **GIVEN** the event started and "jdoe" is registered
- **WHEN** "assistant" selects "completed" for "jdoe"
- **THEN** the list shows "jdoe" as completed

#### Scenario: Remove from the waiting list
- **GIVEN** "jdoe" is on the waiting list of an event tomorrow
- **WHEN** "assistant" selects "remove" for "jdoe" in the waiting list and confirms
- **THEN** the waiting list does not show "jdoe"

### Requirement: Registrations in my bookings
`/bookings` SHALL list the current user's registrations and waiting-list entries of events that have not ended in a section "Events", sorted by start, each linking to the event page; waiting-list entries with "waiting list" and position. Cancelled registrations and ended entries SHALL be shown only with "show cancelled", with reason.

#### Scenario: Upcoming registration
- **GIVEN** "jdoe" is registered for "Laser cutter introduction" on Monday
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the section "Events" lists "Laser cutter introduction" with a link to its page

#### Scenario: Waiting-list entry in my bookings
- **GIVEN** "jdoe" is on the waiting list of "Laser cutter introduction" at position 1
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the section "Events" lists "Laser cutter introduction" with "waiting list" and position 1

## ADDED Requirements

### Requirement: Waiting list on the event page
If the user may join the waiting list, the event page SHALL show the questions, the option "send reminder" and "Join waiting list" instead of "Register". If the user is on the waiting list, it SHALL show the position and "Leave waiting list" with confirmation. For a full event it SHALL show the number of users on the waiting list.

#### Scenario: Join the waiting list from the event page
- **GIVEN** the event has no free place and 1 user on the waiting list
- **WHEN** "anna" opens it and selects "Join waiting list"
- **THEN** "anna" is shown on the waiting list at position 2
