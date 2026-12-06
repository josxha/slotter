## ADDED Requirements

### Requirement: History on the event page
`/events/{id}` SHALL list the event's history entries newest first, each with time, acting user and a summary ("interval and resources changed"). Selecting a change entry SHALL show each changed field as lines like the booking history: unchanged lines plain, removed lines red with "−", added lines green with "+". Resources SHALL use one line per resource with mode and, if not all, the number of instances.

#### Scenario: Show a resource change
- **GIVEN** a history entry where the event blocked 2 instances of "Prusa MK4" before and all instances after
- **WHEN** the user selects the entry
- **THEN** "− Blocks: Prusa MK4 (2 instances)" is shown in red and "+ Blocks: Prusa MK4" in green

### Requirement: Cancellation in the history
Selecting a cancelled entry SHALL show the cancellation reason. The history SHALL also be shown for cancelled and ended events.

#### Scenario: Cancelled event
- **GIVEN** the event was cancelled with reason "Trainer ill"
- **WHEN** the user opens the event and selects the entry "cancelled"
- **THEN** "Trainer ill" is shown
