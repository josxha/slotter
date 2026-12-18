## ADDED Requirements

### Requirement: Keep the duration
In the event form, changing the start date or start time SHALL move the end by the same amount. Changing the end date or end time to a point before the start SHALL move the start so that the previous duration is kept. Changing the end to a point after the start SHALL keep the start. A running event SHALL keep its start.

#### Scenario: Move the start
- **GIVEN** the event form shows start Monday 09:00 and end Monday 11:00
- **WHEN** the user changes the start date to Wednesday
- **THEN** the end is Wednesday 11:00

#### Scenario: Move the start time
- **GIVEN** the event form shows start Monday 09:00 and end Monday 11:00
- **WHEN** the user changes the start time to 10:30
- **THEN** the end is Monday 12:30

#### Scenario: End before the start
- **GIVEN** the event form shows start Monday 09:00 and end Monday 11:00
- **WHEN** the user changes the end time to 08:00
- **THEN** the start is Monday 06:00

#### Scenario: Longer event
- **GIVEN** the event form shows start Monday 09:00 and end Monday 11:00
- **WHEN** the user changes the end time to 12:00
- **THEN** the start is Monday 09:00
