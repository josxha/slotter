## MODIFIED Requirements

### Requirement: Cancellation in the history
Selecting a cancelled entry SHALL show the cancellation reason. An automatic cancellation SHALL show "automatic" instead of the acting user. The history SHALL also be shown for cancelled and ended events.

#### Scenario: Cancelled event
- **GIVEN** the event was cancelled with reason "Trainer ill"
- **WHEN** the user opens the event and selects the entry "cancelled"
- **THEN** "Trainer ill" is shown

#### Scenario: Cancelled automatically
- **GIVEN** the event was cancelled automatically because the minimum was not reached
- **WHEN** the user opens the event
- **THEN** the entry "cancelled" shows "automatic" as acting user
