## MODIFIED Requirements

### Requirement: Coloured opening hours
For each schedule of a resource (default and role-specific) that has a colour, each row of the resource SHALL mark the schedule's effective open windows of the day in that colour, for every viewer; each slot SHALL name the coloured schedules open at that time on hover or focus. The calendar SHALL show a legend with name and colour of each coloured schedule in the shown days.

#### Scenario: Two coloured schedules
- **GIVEN** "Laser cutter" uses "Lab" (green, Monday 12:30–18:30) and, for role "Staff", "Staff hours" (blue, Monday 08:00–12:30)
- **WHEN** "jdoe" without role "Staff" opens Monday
- **THEN** the row "Laser cutter" is marked blue 08:00–12:30 and green 12:30–18:30, the legend shows "Lab" and "Staff hours", and the slot 13:00 names "Lab"

#### Scenario: Schedule without colour
- **GIVEN** "Prusa MK4" uses only "Building" without a colour
- **WHEN** the user opens the calendar
- **THEN** no opening hours are marked for "Prusa MK4" and "Building" is not in the legend
