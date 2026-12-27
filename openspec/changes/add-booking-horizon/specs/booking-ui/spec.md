## ADDED Requirements

### Requirement: Start times within the booking horizon
The booking page SHALL offer only start times within the booking horizon of the selected resource (see bookings, "Start within the booking horizon") and SHALL say how far ahead and until when bookings can start, except for holders of "Ignore booking horizon". For "any" of a group, a start time SHALL be offered if one resource of the group allows it.

#### Scenario: Horizon shown on the booking page
- **GIVEN** "Laser cutter" with booking horizon 10080 minutes and it is Monday 09:00
- **WHEN** "jdoe" selects "Laser cutter" and 1 hour on `/book`
- **THEN** the page says that bookings can start at most 7 days ahead

#### Scenario: Last day of the horizon
- **GIVEN** "Laser cutter" with slot length 60 and booking horizon 10080 minutes and it is Monday 15:00
- **WHEN** "jdoe" selects "Laser cutter", 1 hour and Monday next week on `/book`
- **THEN** the latest start time offered is 15:00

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
- **WHEN** "assistant" selects "Laser cutter", 1 hour and Tuesday next week on `/book`
- **THEN** the details step shows the warning "can be booked at most 7 days ahead"
