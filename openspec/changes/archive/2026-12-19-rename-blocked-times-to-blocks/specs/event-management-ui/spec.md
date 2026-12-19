## MODIFIED Requirements

### Requirement: Manage events permission
The permission catalog SHALL contain "Manage events". Only signed-in users holding it SHALL access `/events/new`, `/events/{id}/edit` and the management functions of `/events` and `/events/{id}`. `/events` and `/events/{id}` SHALL be open to all signed-in users (see event-registration-ui). It SHALL be independent of "Manage blocks" and "Manage resources".

#### Scenario: Without permission
- **GIVEN** a user who holds "Manage blocks" but not "Manage events"
- **WHEN** the user opens `/events/new`
- **THEN** the access denied page is shown

#### Scenario: Participant opens the overview
- **GIVEN** a user who holds no permission
- **WHEN** the user opens `/events`
- **THEN** the events overview is shown without management functions

### Requirement: Event conflict dialog
If saving finds conflicting bookings, the page SHALL show the same dialog as for blocks: user, resources, interval and "keep" or "cancel" per booking, preset to "keep", plus "cancel all". Confirming SHALL save; aborting SHALL save nothing.

#### Scenario: Abort
- **GIVEN** the dialog lists one booking
- **WHEN** the user aborts
- **THEN** neither the event nor the booking changes
