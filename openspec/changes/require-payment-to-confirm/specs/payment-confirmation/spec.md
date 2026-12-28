# Spec Delta

## Purpose

When bookings and event registrations become valid: awaiting payment, confirmation, payment deadline and expiry.

## ADDED Requirements

### Requirement: Awaiting payment and confirmed
A booking or event registration with an amount (total or fee) above 0 SHALL be "awaiting payment" after saving until its payments cover the amount (see bookings, "Payment status"); then it SHALL be "confirmed" with the time. With an amount of 0, a budget charge or a wallet payment that covers the amount, it SHALL be confirmed when saving. Bookings of events SHALL be confirmed when saved.

#### Scenario: Manual payment confirms
- **GIVEN** "jdoe" booked "Laser cutter" with total 12.00 and the booking is awaiting payment
- **WHEN** "assistant" holds "Book for others" and marks it as paid with the payment details "R-1042"
- **THEN** the booking is confirmed

#### Scenario: Charged booking confirmed at once
- **GIVEN** "jdoe" is a member of "Drone prototype" and "Laser cutter" costs 12.00 for the chosen time
- **WHEN** "jdoe" books it on "Drone prototype"
- **THEN** the booking is confirmed

#### Scenario: Wallet covers part
- **GIVEN** the wallet of "jdoe" has balance 8.00 and "Laser cutter" costs 12.00 for the chosen time
- **WHEN** "jdoe" books it with "Use wallet balance"
- **THEN** the booking is awaiting payment with 4.00 open

#### Scenario: Free booking
- **WHEN** "jdoe" books "Soldering station" with total 0.00
- **THEN** the booking is confirmed

### Requirement: Confirmed stays confirmed
A confirmed booking or registration SHALL stay confirmed when a later change leaves an amount open (see wallets, "Changing a paid booking") or a payment is marked as not paid.

#### Scenario: Longer booking after confirmation
- **GIVEN** "jdoe" has a confirmed booking with total 12.00 paid from the wallet
- **WHEN** "assistant" extends it so that the total is 18.00
- **THEN** the booking is confirmed with 6.00 open

### Requirement: Awaiting payment holds the place
A booking awaiting payment SHALL count against the resource's instances (see bookings, "Instances limit concurrent bookings") and a registration awaiting payment against the event's places (see event-registration, "Places are never exceeded"), like confirmed ones. Of two users who book the last instance or register for the last place at the same moment, the one saved first SHALL hold it.

#### Scenario: Second user while the first one pays
- **GIVEN** "Laser cutter" with 1 instance is booked by "jdoe" Monday 13:00–14:00 and the booking is awaiting payment
- **WHEN** "anna" books it Monday 13:00–14:00
- **THEN** the booking is rejected with "Laser cutter is already booked 13:00–14:00"

### Requirement: Payment deadline
A booking or registration awaiting payment SHALL have a payment deadline: the time of saving plus the configured `Payments:Deadline` (a duration, default 24 hours), but never later than its start. A change of the start SHALL move a deadline after the new start to the new start. The deadline SHALL be shown to the user it is for and to staff who see its payment status.

#### Scenario: Default deadline
- **GIVEN** `Payments:Deadline` is not configured and it is Monday 10:00
- **WHEN** "jdoe" books "Laser cutter" with total 12.00 for Friday 13:00–14:00
- **THEN** the booking is awaiting payment until Tuesday 10:00

#### Scenario: Deadline at the start
- **GIVEN** it is Monday 10:00
- **WHEN** "jdoe" books "Laser cutter" with total 12.00 for Monday 13:00–14:00
- **THEN** the booking is awaiting payment until Monday 13:00

### Requirement: Expiry
A booking or registration still awaiting payment at its deadline SHALL be cancelled by the system within a minute with the reason "not paid in time". Payments from the wallet SHALL be refunded (see wallets, "Refund on cancellation"). The cancellation SHALL be recorded like other cancellations, with the reason and without acting user.

#### Scenario: Not paid in time
- **GIVEN** "jdoe" has a booking of "Laser cutter" awaiting payment until Tuesday 10:00
- **WHEN** it is Tuesday 10:01
- **THEN** the booking shows "cancelled" with "not paid in time" and "Laser cutter" is free again

#### Scenario: Wallet part refunded
- **GIVEN** "jdoe" has a booking with total 12.00, 8.00 from the wallet, awaiting payment until Tuesday 10:00
- **WHEN** it is Tuesday 10:01
- **THEN** the wallet of "jdoe" shows a refund of 8.00

### Requirement: Payment emails
While awaiting payment, the booking or registration confirmation email SHALL state "awaiting payment", the open amount and the deadline. When it becomes confirmed after saving, the user SHALL get an email that it is confirmed. On expiry, the user SHALL get an email with the reason. Reminders SHALL be sent only for confirmed bookings and registrations. A failed delivery SHALL NOT undo the operation.

#### Scenario: Confirmation states the deadline
- **WHEN** "jdoe" books "Laser cutter" with total 12.00 awaiting payment until Tuesday 10:00
- **THEN** the email to "jdoe" states "awaiting payment", 12.00 and Tuesday 10:00

#### Scenario: Email after payment
- **GIVEN** "jdoe" has a booking awaiting payment
- **WHEN** "assistant" marks it as paid
- **THEN** "jdoe" receives an email that the booking is confirmed

#### Scenario: Email on expiry
- **GIVEN** "jdoe" has a registration awaiting payment until Tuesday 10:00
- **WHEN** it is Tuesday 10:01
- **THEN** "jdoe" receives an email that the registration was cancelled because it was not paid in time

### Requirement: Payment confirmation events
The system SHALL record "booking confirmed" and "registration confirmed" in the event log with the user, the booking or event and the time, when a booking or registration becomes confirmed after saving.

#### Scenario: Log a confirmation
- **GIVEN** "jdoe" has a registration for "Laser cutter introduction" awaiting payment
- **WHEN** "jdoe" pays the fee from the wallet
- **THEN** the event log shows "registration confirmed" for "jdoe" and "Laser cutter introduction"
