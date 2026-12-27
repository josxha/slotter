## MODIFIED Requirements

### Requirement: Payment status
A booking with a total above 0 SHALL be "not paid" until a holder of "Book for others" marks it "paid" (and back) or it is charged to a project ("paid via <project>", see projects). Each change SHALL be kept with status, time and acting user, in the history and as "booking payment changed" in the event log. The system SHALL NOT collect payments. Bookings with total 0 SHALL have no payment status. Cancelling a booking or changing it apart from its project SHALL NOT change its payment status.

#### Scenario: Paid at the desk
- **GIVEN** "jdoe" has a booking of "Laser cutter" with total 12.00
- **WHEN** "assistant" holds "Book for others" and marks it as paid
- **THEN** the booking shows "paid" with the time and "assistant"

#### Scenario: Without permission
- **GIVEN** "jdoe" holds "Book resources" and has a booking with total 12.00
- **WHEN** "jdoe" tries to mark it as paid
- **THEN** the change is rejected and the booking stays "not paid"

#### Scenario: Free booking
- **GIVEN** a booking with total 0.00
- **WHEN** "assistant" opens its details page
- **THEN** no payment status is shown

#### Scenario: Charged booking
- **GIVEN** "jdoe" has a booking with total 12.00 charged to "Drone prototype"
- **WHEN** "assistant" opens its details page
- **THEN** the details page shows "paid via Drone prototype" and offers no "Mark as not paid"
