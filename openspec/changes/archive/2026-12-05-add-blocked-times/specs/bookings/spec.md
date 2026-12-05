## MODIFIED Requirements

### Requirement: Instances limit concurrent bookings
At every moment of the interval, the number of bookings of a resource that overlap it, including the new one, plus the instances blocked by blocked times (see blocked-times) SHALL NOT exceed the resource's number of instances. Two intervals SHALL overlap if each starts before the other ends; adjacent bookings SHALL NOT overlap. A violation SHALL name the resource and the time range of the conflicting bookings, or the period and reason of the blocked time.

#### Scenario: Resource already booked
- **GIVEN** "Laser cutter" with 1 instance is booked Monday 13:00–14:00
- **WHEN** "anna" books it Monday 13:30–14:30
- **THEN** the booking is rejected with "Laser cutter is already booked 13:00–14:00"

#### Scenario: Adjacent booking
- **GIVEN** the same booking
- **WHEN** "anna" books "Laser cutter" Monday 14:00–15:00
- **THEN** the booking is saved

#### Scenario: Second instance free
- **GIVEN** "Prusa MK4" with 2 instances is booked once Monday 13:00–14:00
- **WHEN** "anna" books it Monday 13:00–14:00
- **THEN** the booking is saved

#### Scenario: Instances full at one moment
- **GIVEN** "Prusa MK4" with 2 instances is booked 13:00–14:00 and 13:30–15:00
- **WHEN** "anna" books it 13:45–14:15
- **THEN** the booking is rejected

#### Scenario: Instances free at every moment
- **GIVEN** "Prusa MK4" with 2 instances is booked 13:00–14:00 and 14:00–15:00
- **WHEN** "anna" books it 13:30–14:30
- **THEN** the booking is saved

#### Scenario: Booking and blocked instance
- **GIVEN** "Prusa MK4" with 2 instances is booked 13:00–14:00 and 1 instance is blocked Monday 08:00–18:00 with reason "Maintenance"
- **WHEN** "anna" books it 13:30–14:30
- **THEN** the booking is rejected with "Prusa MK4 is blocked Monday 08:00–18:00: Maintenance"

#### Scenario: Concurrent requests for the last instance
- **GIVEN** "Laser cutter" with 1 instance is free Monday 13:00–14:00
- **WHEN** "jdoe" and "anna" save a booking for that interval at the same time
- **THEN** exactly one booking is saved and the other request reports the conflict
