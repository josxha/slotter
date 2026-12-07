## MODIFIED Requirements

### Requirement: Events navigation entry
The main navigation SHALL show "Events" as a top-level entry after "Bookings" to all signed-in users. The administration navigation SHALL NOT list it.

#### Scenario: Entry shown
- **GIVEN** a user whose only permission is "Manage events"
- **WHEN** the user opens any page
- **THEN** the main navigation shows "Events" and no administration group is shown

#### Scenario: Entry for participants
- **GIVEN** a signed-in user without permissions
- **WHEN** the user opens any page
- **THEN** the main navigation shows "Events"
