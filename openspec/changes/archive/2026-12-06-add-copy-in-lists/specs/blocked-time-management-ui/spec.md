## ADDED Requirements

### Requirement: Copy a blocked time
The blocked time list SHALL offer "copy" for every blocked time that belongs to no event. It SHALL open the new blocked time form filled with the resources, period, instances and reason of that blocked time. Nothing SHALL be saved until the user saves the form; saving SHALL check conflicts as for a new blocked time.

#### Scenario: Maintenance next week
- **GIVEN** a blocked time "Maintenance" for "Laser cutter" on Monday 08:00–10:00
- **WHEN** the user chooses "copy", sets the date to the next Monday and saves
- **THEN** a second blocked time exists on the next Monday 08:00–10:00, and the first is unchanged
