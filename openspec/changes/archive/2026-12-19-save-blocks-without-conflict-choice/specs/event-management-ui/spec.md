## MODIFIED Requirements

### Requirement: Event conflict dialog
If saving finds conflicting bookings, the page SHALL show them with user, resources, interval and a choice "keep" or "cancel" per booking, preset to "keep", plus "cancel all". Confirming SHALL save; aborting SHALL save nothing.

#### Scenario: Abort
- **GIVEN** the dialog lists one booking
- **WHEN** the user aborts
- **THEN** neither the event nor the booking changes
