## ADDED Requirements

### Requirement: Copy a schedule
The schedule list SHALL offer "copy" for every schedule. It SHALL open the new schedule form filled with the parent, validity, weekly hours and exceptions of that schedule and the name followed by "(copy)". Nothing SHALL be saved until the user saves the form.

#### Scenario: Next semester
- **GIVEN** a schedule "Winter semester" open Monday 09:00–18:00 with an exception on 2026-12-24
- **WHEN** the user chooses "copy", renames it to "Summer semester", changes the validity and saves
- **THEN** a second schedule "Summer semester" exists with the same hours and exception, and "Winter semester" is unchanged
