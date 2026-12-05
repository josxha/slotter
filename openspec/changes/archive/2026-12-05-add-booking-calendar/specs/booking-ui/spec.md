## ADDED Requirements

### Requirement: Preselected interval
`/book?resource={id}&start={start}&end={end}` (local times, ISO 8601) SHALL preselect the resource, the duration end − start, the day and the start time, and show the details step. If the interval is not a free start time for this duration (see Start times), the page SHALL show the start times of that day with this duration instead, without error message. Invalid or past values SHALL be ignored.

#### Scenario: Free interval
- **GIVEN** "Laser cutter" is free Monday 13:00–15:00 for "jdoe"
- **WHEN** "jdoe" opens `/book?resource=3&start=2026-03-02T13:00&end=2026-03-02T15:00`
- **THEN** the details step for "Laser cutter", Monday 13:00–15:00 is shown

#### Scenario: Taken in the meantime
- **GIVEN** "Laser cutter" was booked Monday 13:00–14:00 after the link was created
- **WHEN** "jdoe" opens the link for 13:00–15:00
- **THEN** the start times of Monday for 2 hours are shown without 13:00
