## MODIFIED Requirements

### Requirement: Event page
`/events/{id}` SHALL show name, description, period, fee, free places and the registration state of the current user. If the user may register, it SHALL show the questions, the option "send reminder" and the button "Register"; if registered and not started, "Cancel registration" with confirmation. Holders of "Manage events" SHALL also get "Edit", "Copy", "Cancel event", the participant list and the history.

#### Scenario: Register from the event page
- **GIVEN** "Laser cutter introduction" has 2 free places
- **WHEN** "jdoe" opens it, checks the required question and selects "Register"
- **THEN** "jdoe" is shown as registered and the page shows 1 free place

#### Scenario: Full event
- **GIVEN** the event has no free place
- **WHEN** "anna" opens it
- **THEN** "Register" is disabled and "no places left" is shown

### Requirement: Registration settings in the event form
The event form SHALL offer to turn "Registration" on or off, registration access ("all signed-in users" or selected roles), completion role (roles the user may pass on, without `Administrator`) and a list of questions with label, type, choices or maximum length, required and link, which can be added, removed and reordered. Settings SHALL be hidden while registration is off.

#### Scenario: Add a quiz question
- **WHEN** the user turns on "Registration", adds a required checkbox "I passed the online quiz" with link `https://example.org/quiz` and saves
- **THEN** the event page shows the question with the label as link

### Requirement: Sort and search participants
The participant list SHALL be sorted by registration time and sortable by name, registration time, paid or completed. A search field SHALL filter it by name and email, case-insensitive.

#### Scenario: Search a participant
- **GIVEN** "jdoe" and "anna" are registered
- **WHEN** the manager searches "anna"
- **THEN** only "anna" is listed

