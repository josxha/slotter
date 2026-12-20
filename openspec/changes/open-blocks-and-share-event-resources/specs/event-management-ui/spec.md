## MODIFIED Requirements

### Requirement: Event form
`/events/new` and `/events/{id}/edit` SHALL offer name, description, start and end date and time (to the minute), places, fee per participant, responsible user (search by name, user name or email), resource selections "Uses" and "Blocks" (multi-select, all resources of a group selectable, a resource in one or both) with instances per resource and selection ("all" or a number), and the registration settings (see event-registration-ui). Validation messages SHALL appear at the fields.

#### Scenario: Odd end time
- **WHEN** the user enters start 09:45 and end 11:15
- **THEN** the form accepts both times without rounding

#### Scenario: Instances per resource
- **WHEN** the user adds "Laser cutter" to "Uses" and "Prusa MK4" with 4 instances to "Blocks" with 2 instances
- **THEN** the event is saved using "Laser cutter" and blocking 2 of 4 instances of "Prusa MK4"

#### Scenario: Resource in both selections
- **WHEN** the user adds "Prusa MK4" with 4 instances to "Uses" with 1 instance and to "Blocks" with 1 instance
- **THEN** the event is saved using 1 of 4 and blocking 1 of 4 instances of "Prusa MK4"
