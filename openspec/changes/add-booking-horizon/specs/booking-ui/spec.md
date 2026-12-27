## ADDED Requirements

### Requirement: Start times within the booking horizon
The booking page and the staff edit form SHALL offer only start times within the booking horizon of the selected resource (see bookings, "Start within the booking horizon"), except for holders of "Ignore booking horizon". A day without such start times SHALL say that the resource can be booked at most the horizon ahead. For "any" of a group, a start time SHALL be offered if one resource of the group allows it.

#### Scenario: No start times beyond the horizon
- **GIVEN** "Laser cutter" with booking horizon 10080 minutes is free all day and it is Monday 09:00
- **WHEN** "jdoe" selects "Laser cutter" and Tuesday next week on `/book`
- **THEN** no start times are offered
- **AND** the page says that "Laser cutter" can be booked at most 7 days ahead

#### Scenario: Last day of the horizon
- **GIVEN** "Laser cutter" with slot length 60 and booking horizon 10080 minutes is free all day and it is Monday 09:00
- **WHEN** "jdoe" selects "Laser cutter" and Monday next week on `/book`
- **THEN** the latest start time offered is 09:00

## MODIFIED Requirements

### Requirement: Warnings for overridden rules
For holders of "Ignore buffer times", "Ignore minimum duration" or "Ignore booking horizon", the booking page SHALL also offer start times and durations that only violate these rules, and the details step SHALL show the warnings before saving.

#### Scenario: Duration below the minimum
- **GIVEN** "Embroidery machine" with minimum duration 120 and "assistant" holds "Ignore minimum duration"
- **WHEN** "assistant" selects "Embroidery machine" and 1 hour on `/book`
- **THEN** start times are offered
- **AND** the details step shows the warning "shorter than the minimum duration"

#### Scenario: Start beyond the horizon with warning
- **GIVEN** "Laser cutter" with booking horizon 10080 minutes and it is Monday 09:00; "assistant" holds "Book resources" and "Ignore booking horizon"
- **WHEN** "assistant" selects "Laser cutter", Tuesday next week and 13:00 on `/book`
- **THEN** the details step shows the warning "more than 7 days ahead"
