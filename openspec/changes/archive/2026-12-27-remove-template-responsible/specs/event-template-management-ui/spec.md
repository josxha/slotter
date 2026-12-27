## MODIFIED Requirements

### Requirement: Event template form
`/events/templates/new` and `/events/templates/{id}/edit` SHALL offer the fields of the event form (see event-management-ui, "Event form"; event-registration-ui, "Registration settings in the event form") with a duration instead of start and end, and without responsible user. Validation messages SHALL appear at the fields.

#### Scenario: Save a template
- **WHEN** the user enters "Laser cutter introduction" and duration 90 minutes and saves
- **THEN** the template list shows "Laser cutter introduction" with duration 90 minutes
