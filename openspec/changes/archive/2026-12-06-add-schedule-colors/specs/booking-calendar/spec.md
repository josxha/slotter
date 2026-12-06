## ADDED Requirements

### Requirement: Coloured opening hours
For each schedule of a resource (default and role-specific) that has a colour, each row of the resource SHALL show the schedule's effective open windows of the day as a background band in that colour, for every viewer; the tooltip of a slot SHALL name the coloured schedules open at that time. Below the grid the calendar SHALL show a legend with name and colour of each coloured schedule in the shown days.

#### Scenario: Two coloured schedules
- **GIVEN** "Laser cutter" uses "Lab" (green, Monday 12:30–18:30) and, for role "Staff", "Staff hours" (blue, Monday 08:00–12:30)
- **WHEN** "jdoe" without role "Staff" opens Monday
- **THEN** the row "Laser cutter" shows a blue band 08:00–12:30 and a green band 12:30–18:30, the legend shows "Lab" and "Staff hours", and the slot 12:00 names "Lab"

#### Scenario: Schedule without colour
- **GIVEN** "Prusa MK4" uses only "Building" without a colour
- **WHEN** the user opens the calendar
- **THEN** no band is shown for "Prusa MK4" and "Building" is not in the legend
