## ADDED Requirements

### Requirement: Awaiting payment on booking pages
After saving, the booking page, the details page and the views "My bookings" and "All bookings" SHALL show a booking awaiting payment as "awaiting payment until <deadline>" with the open amount (see payment-confirmation). The details page SHALL state how it can be paid: from the wallet if offered, otherwise manually. "All bookings" SHALL also filter by "awaiting payment".

#### Scenario: Saved awaiting payment
- **GIVEN** "jdoe" belongs to no budget and has no wallet balance, and "Laser cutter" costs 12.00 for the chosen time
- **WHEN** "jdoe" saves the booking
- **THEN** the page shows "awaiting payment until" with the deadline and 12.00 open

#### Scenario: Filter awaiting payment
- **GIVEN** "desk" holds "View bookings"; one booking is awaiting payment and one is confirmed
- **WHEN** "desk" filters "All bookings" by "awaiting payment"
- **THEN** only the awaiting booking is listed
