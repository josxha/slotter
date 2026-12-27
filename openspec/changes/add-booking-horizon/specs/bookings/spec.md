## ADDED Requirements

### Requirement: Start within the booking horizon
A booking SHALL be rejected if its start lies later than the current local time plus the booking horizon of its resource (see resources); the end SHALL NOT count. The message SHALL name the latest possible start. A change SHALL keep an unchanged start beyond the horizon. Bookings of events and blocks SHALL NOT be limited by the horizon.

#### Scenario: Start beyond the horizon
- **GIVEN** "Laser cutter" with booking horizon 10080 minutes and it is Monday 09:00
- **WHEN** "jdoe" books "Laser cutter" for Tuesday 13:00–14:00 next week
- **THEN** the booking is rejected with "can be booked at most 7 days ahead, latest start Monday 09:00 next week"

#### Scenario: Start within the horizon
- **GIVEN** "Laser cutter" with booking horizon 10080 minutes and it is Monday 09:00
- **WHEN** "jdoe" books "Laser cutter" for Friday 13:00–14:00
- **THEN** the booking is saved

#### Scenario: Unchanged start after the horizon was shortened
- **GIVEN** "jdoe" has "Laser cutter" Tuesday 13:00–14:00 next week and "Laser cutter" now has booking horizon 1440 minutes
- **WHEN** "assistant" changes the end to 15:00
- **THEN** the booking ends at 15:00

#### Scenario: Event beyond the horizon
- **GIVEN** "Laser cutter" with booking horizon 1440 minutes and it is Monday 09:00
- **WHEN** an event using "Laser cutter" Tuesday 13:00–14:00 next week is saved
- **THEN** the event's booking is saved

### Requirement: Ignore the booking horizon
The permission catalog SHALL contain "Ignore booking horizon" in the category "Bookings". When the booking user holds it (`Administrator` holds it implicitly), a start beyond the booking horizon SHALL be reported as a warning and SHALL NOT prevent saving. "Book for others" alone SHALL NOT lift the horizon, also not when booking for another user.

#### Scenario: Staff books beyond the horizon
- **GIVEN** "Laser cutter" with booking horizon 10080 minutes and it is Monday 09:00; "assistant" holds "Book resources" and "Ignore booking horizon"
- **WHEN** "assistant" books "Laser cutter" for Tuesday 13:00–14:00 next week
- **THEN** the booking is saved with the warning "can be booked at most 7 days ahead"

#### Scenario: Book for others is limited
- **GIVEN** "Laser cutter" with booking horizon 10080 minutes and it is Monday 09:00; "assistant" holds "Book for others" but not "Ignore booking horizon"
- **WHEN** "assistant" books "Laser cutter" for "jdoe" for Tuesday 13:00–14:00 next week
- **THEN** the booking is rejected with "can be booked at most 7 days ahead, latest start Monday 09:00 next week"
