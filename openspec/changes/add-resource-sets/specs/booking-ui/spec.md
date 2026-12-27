## ADDED Requirements

### Requirement: No members on the booking page
The booking page and the staff edit form SHALL NOT offer members (see resources, "Members are not bookable").

#### Scenario: Members not offered
- **GIVEN** the set "Prusa MK4" with the member "Prusa MK4 Left"
- **WHEN** "jdoe" opens `/book`
- **THEN** "Prusa MK4" is offered and "Prusa MK4 Left" is not


### Requirement: Blocked members on the booking page
For a selected set, the booking page SHALL show the blocks of its members that overlap the shown month as a note with the member name, period ("until further notice" if open) and reason. Days and start times SHALL stay free while another instance is free.

#### Scenario: Member blocked
- **GIVEN** the set "Prusa MK4" with the members "Prusa MK4 Left" and "Prusa MK4 Right" and a block of "Prusa MK4 Right" Monday 08:00–18:00 with reason "Broken nozzle"
- **WHEN** "jdoe" selects "Prusa MK4"
- **THEN** the page shows "Prusa MK4 Right blocked Monday 08:00–18:00: Broken nozzle" and Monday is selectable
