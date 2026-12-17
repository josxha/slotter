## MODIFIED Requirements

### Requirement: Change a booking
Holders of "Book for others" (`Administrator` included) SHALL change bookings until their end, for other users and for themselves: interval, resources, option values, note, attribute values and "send reminder". Other users SHALL NOT change bookings, also not their own. A change SHALL be checked like a new booking for the booking's user with the changing user as booking user, excluding the booking itself from conflicts; an unchanged start in the past SHALL be allowed. Prices SHALL be recomputed.

#### Scenario: Own booking
- **GIVEN** "jdoe" holds "Book resources" and has a booking
- **WHEN** "jdoe" tries to change it
- **THEN** the change is rejected with "own bookings cannot be changed; cancel and book again"

#### Scenario: Staff changes an own booking
- **GIVEN** "assistant" holds "Book for others" and has "Prusa MK4" Monday 13:00–15:00
- **WHEN** "assistant" changes the end to 16:00 and "Prusa MK4" is free until 16:00
- **THEN** the booking ends at 16:00 and the price is recomputed

#### Scenario: Staff extends a running booking
- **GIVEN** "assistant" holds "Book for others"; "jdoe" has "Prusa MK4" Monday 13:00–15:00 and it is Monday 14:00
- **WHEN** "assistant" changes the end to 16:00 and "Prusa MK4" is free until 16:00
- **THEN** the booking ends at 16:00 and the price is recomputed

#### Scenario: Change into a conflict
- **GIVEN** "Laser cutter" with 1 instance is also booked by "anna" Monday 15:00–16:00
- **WHEN** "assistant" changes the booking of "jdoe" to Monday 14:00–15:30
- **THEN** the change is rejected with "Laser cutter is already booked 15:00–16:00"
