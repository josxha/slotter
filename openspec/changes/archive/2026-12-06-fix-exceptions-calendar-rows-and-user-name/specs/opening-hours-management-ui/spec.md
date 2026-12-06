## MODIFIED Requirements

### Requirement: Manage exceptions in the form
The schedule form SHALL list the schedule's exceptions sorted by start date and SHALL allow adding, editing and removing them (date or date range, reason, closed or own time windows). The exception dialog SHALL NOT close while the reason is empty and SHALL show the error at the reason field.

#### Scenario: Add a holiday
- **WHEN** the user adds a closed exception "Labour Day" on 2027-05-01 and saves
- **THEN** the exception is listed and 2027-05-01 is closed

#### Scenario: Remove an exception
- **WHEN** the user removes the exception "Labour Day" and saves
- **THEN** 2027-05-01 follows the weekly windows again

#### Scenario: Exception without reason
- **WHEN** the user leaves the reason empty in the exception dialog and applies
- **THEN** the dialog stays open and the reason field shows "Reason is required."
