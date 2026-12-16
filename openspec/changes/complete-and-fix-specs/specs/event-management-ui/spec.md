## MODIFIED Requirements

### Requirement: Manage events permission
The permission catalog SHALL contain "Manage events". Only signed-in users holding it SHALL access `/events/new`, `/events/{id}/edit` and the management functions of `/events` and `/events/{id}`. `/events` and `/events/{id}` SHALL be open to all signed-in users (see event-registration-ui). It SHALL be independent of "Manage blocked times" and "Manage resources".

#### Scenario: Without permission
- **GIVEN** a signed-in user with "Manage blocked times" but not "Manage events"
- **WHEN** the user opens `/events/new`
- **THEN** the access denied page is shown

#### Scenario: Participant opens the overview
- **GIVEN** a signed-in user without permissions
- **WHEN** the user opens `/events`
- **THEN** the events overview is shown without management functions

