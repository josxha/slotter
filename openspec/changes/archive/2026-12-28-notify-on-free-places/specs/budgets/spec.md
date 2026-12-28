## REMOVED Requirements

### Requirement: Waiting-list reservations
**Reason**: Joining a waiting list no longer takes a payment or reservation (see event-waiting-list, "Join the waiting list"); users charge a budget when they register for a free place.
**Migration**: Existing reservations are released.

## MODIFIED Requirements

### Requirement: Remaining amount
The used amount of a budget SHALL be the sum of the charges of bookings that are not cancelled and of registrations that are registered. The income SHALL be the sum of the paid fees of registered participants of events on the budget (see "Events on a budget"). The remaining amount SHALL be the amount plus the income minus the used amount.

#### Scenario: Cancelled booking releases its charge
- **GIVEN** "Drone prototype" with amount 500.00 has charges of 100.00 and 50.00
- **WHEN** the booking with 50.00 is cancelled
- **THEN** "Drone prototype" shows used 100.00 and remaining 400.00

#### Scenario: Reserved by a waiting-list entry
- **GIVEN** "Drone prototype" with amount 500.00 has charges of 100.00
- **WHEN** "jdoe" joins the waiting list of a workshop with fee 20.00
- **THEN** "Drone prototype" shows used 100.00 and remaining 400.00

#### Scenario: Income of an event
- **GIVEN** "Drone prototype" with amount 500.00 has charges of 100.00 and the event "Drone workshop" on it
- **WHEN** a participant's fee of 30.00 for "Drone workshop" is marked paid
- **THEN** "Drone prototype" shows income 30.00 and remaining 430.00

### Requirement: Budget limit
A charge SHALL be rejected with "<budget>: budget exceeded (remaining <amount>)" if the remaining amount after it would be below 0, unless the budget may be overdrawn; then there SHALL be no lower limit. The check SHALL also hold for concurrent charges.

#### Scenario: Budget exceeded
- **GIVEN** "Drone prototype" has 10.00 remaining and may not be overdrawn
- **WHEN** "jdoe" books with total 12.00 and charges it to "Drone prototype"
- **THEN** the booking is rejected with "Drone prototype: budget exceeded (remaining 10.00)"

#### Scenario: Overdrawn budget
- **GIVEN** "Drone prototype" has 10.00 remaining and may be overdrawn
- **WHEN** "jdoe" books with total 12.00 and charges it to "Drone prototype"
- **THEN** the booking is saved and "Drone prototype" shows remaining -2.00
