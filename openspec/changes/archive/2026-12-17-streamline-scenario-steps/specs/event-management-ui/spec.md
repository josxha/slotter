## MODIFIED Requirements

### Requirement: Manage events permission
The permission catalog SHALL contain "Manage events". Only signed-in users holding it SHALL access `/events/new`, `/events/{id}/edit` and the management functions of `/events` and `/events/{id}`. `/events` and `/events/{id}` SHALL be open to all signed-in users (see event-registration-ui). It SHALL be independent of "Manage blocked times" and "Manage resources".

#### Scenario: Without permission
- **GIVEN** a user who holds "Manage blocked times" but not "Manage events"
- **WHEN** the user opens `/events/new`
- **THEN** the access denied page is shown

#### Scenario: Participant opens the overview
- **GIVEN** a user who holds no permission
- **WHEN** the user opens `/events`
- **THEN** the events overview is shown without management functions

### Requirement: Events navigation entry
The main navigation SHALL show "Events" as a top-level entry after "Bookings" to all signed-in users. The administration navigation SHALL NOT list it.

#### Scenario: Entry shown
- **GIVEN** a user who holds only "Manage events"
- **WHEN** the user opens any page
- **THEN** the main navigation shows "Events" and no administration group is shown

#### Scenario: Entry for participants
- **GIVEN** a user who holds no permission
- **WHEN** the user opens any page
- **THEN** the main navigation shows "Events"

### Requirement: Localized event pages
All texts of the event pages and emails SHALL be available in English and German. Dates and times SHALL be local wall-clock times of the installation.

#### Scenario: German page
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/events`
- **THEN** all labels are German
