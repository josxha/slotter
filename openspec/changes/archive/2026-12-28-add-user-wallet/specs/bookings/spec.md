## MODIFIED Requirements

### Requirement: Payment status
A booking with a total above 0 SHALL be "paid" when its payments cover the total, otherwise "not paid" with the open amount. Payments are a budget charge ("paid via <budget>", see budgets), or wallet and manual payments (see wallets, "Manual payment"). Each change SHALL be kept with source, amount, time and acting user in the history and as "booking payment changed" in the event log. The system SHALL NOT collect payments. Bookings with total 0 SHALL have no payment status.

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

#### Scenario: Wallet balance below the total
- **GIVEN** the wallet of "jdoe" has balance 8.00
- **WHEN** "jdoe" books with total 12.00 and uses the wallet balance
- **THEN** the booking is "not paid" with 8.00 from the wallet and 4.00 open

## ADDED Requirements

### Requirement: Manual payment
A manual payment is paid outside Slotter, e.g. at the desk. Holders of "Book for others" SHALL mark the open amount of a booking not charged to a budget as paid manually, with optional payment details (at most 200 characters, e.g. a transaction ID), and mark it as not paid again, which removes the manual payments. Payment details SHALL be shown to holders of "Book for others" and in the history.

#### Scenario: Payment details
- **GIVEN** "jdoe" has a booking with total 12.00 and "assistant" holds "Book for others"
- **WHEN** "assistant" marks it as paid with payment details "Receipt 1042"
- **THEN** the booking shows "paid" and the payment details "Receipt 1042"

#### Scenario: Rest after the wallet
- **GIVEN** "jdoe" has a booking with total 12.00 with 8.00 from the wallet
- **WHEN** "assistant" marks it as paid
- **THEN** the booking is "paid" with 8.00 from the wallet and 4.00 manual
