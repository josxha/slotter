# Spec Delta

## Purpose

Lending resources: lendable resources, loans from hand-over to return, free-text devices, extension, overdue loans and late fees.

## ADDED Requirements

### Requirement: Lendable resources
A single resource or a set SHALL be lendable or not (default not), from its group unless overridden (see resources, "Settings from the group"). Every booking of a lendable resource SHALL be a loan, also for others. Bookings of events SHALL NOT be loans. Changing whether a resource is lendable SHALL NOT change existing bookings.

#### Scenario: Booking of a lendable resource
- **GIVEN** "Camera" is lendable
- **WHEN** "jdoe" books "Camera" Monday 10:00 to Wednesday 10:00
- **THEN** the booking is a loan in the state "reserved"

#### Scenario: Event using a lendable resource
- **GIVEN** "Camera" is lendable
- **WHEN** an event using "Camera" Monday 10:00–12:00 is saved
- **THEN** the event's booking is not a loan

### Requirement: Loan states
A loan SHALL be "reserved" until it is handed over, then "lent", and "returned" once completed. A lent loan SHALL be "overdue" from its end until it is returned. A cancelled loan SHALL be "cancelled". A loan SHALL be cancellable only while reserved.

#### Scenario: Overdue
- **GIVEN** "jdoe" has a lent loan of "Camera" that ended an hour ago
- **WHEN** "desk" opens its details page
- **THEN** the loan shows "overdue"

#### Scenario: Lent loan not cancellable
- **GIVEN** "jdoe" has a lent loan of "Camera"
- **WHEN** "desk" tries to cancel it
- **THEN** the cancellation is rejected with "loan has been handed over"

### Requirement: Changing a loan
A loan SHALL be changed like a booking only while reserved and only to another lendable resource; a booking that is no loan SHALL NOT be changed to a lendable resource. After the hand-over, a loan SHALL change only by changing its devices, extending and returning it.

#### Scenario: Lent loan not changeable
- **GIVEN** "jdoe" has a lent loan of "Camera"
- **WHEN** "desk" tries to change its end
- **THEN** the change is rejected with "loan has been handed over"

### Requirement: Hand-over
Holders of "Complete bookings" SHALL hand over a reserved loan from the local day of its start until its end, with answers to its hand-over fields (see booking-fields). Required hand-over fields SHALL be answered; otherwise the hand-over SHALL be rejected with a message at the field. The loan SHALL store the time, the acting user and the answers.

#### Scenario: Device handed over
- **GIVEN** "Camera" has the hand-over field "Device complete and working" (checkbox, required) and "jdoe" has a reserved loan starting today
- **WHEN** "desk" hands it over with "Device complete and working" checked
- **THEN** the loan is "lent" and shows "Device complete and working: yes" with "desk"

#### Scenario: Hand-over before the start day
- **GIVEN** "jdoe" has a reserved loan of "Camera" starting tomorrow
- **WHEN** "desk" tries to hand it over
- **THEN** the hand-over is rejected with "loan starts on a later day"

#### Scenario: Not handed over
- **GIVEN** "jdoe" had a reserved loan of "Camera" that ended yesterday
- **WHEN** "desk" opens its details page
- **THEN** the loan shows "not picked up" and offers no hand-over

### Requirement: Free-text devices
A loan SHALL list further devices as free text: up to 20 lines, each at most 200 characters, empty lines dropped. The user SHALL enter them when booking; holders of "Complete bookings" SHALL change them until the loan is returned. They SHALL be shown on the details page, kept in the history and listed in the booking confirmation email.

#### Scenario: Devices when booking
- **GIVEN** "Camera" is lendable
- **WHEN** "jdoe" books "Camera" with the devices "Tripod" and "SD card 64 GB"
- **THEN** the loan shows the devices "Tripod" and "SD card 64 GB"

#### Scenario: Too many devices
- **WHEN** "jdoe" books a lendable resource with 21 devices
- **THEN** the booking is rejected with a message at the devices

### Requirement: Returning a loan
A loan SHALL be returned by completing it (see booking-completion) once it is lent, also before its end. A reserved loan SHALL NOT be completed. Returning before the end SHALL free the resource from the return on and SHALL NOT change the price. A loan returned before its start SHALL free its resource for the whole interval.

#### Scenario: Early return
- **GIVEN** "Camera" with 1 instance is lent to "jdoe" until Friday 10:00 and it is Wednesday 10:00
- **WHEN** "desk" completes the loan
- **THEN** the loan is "returned" with its price unchanged and "anna" can book "Camera" Thursday 10:00–12:00

#### Scenario: Return of a reserved loan
- **GIVEN** "jdoe" has a reserved loan of "Camera" starting today
- **WHEN** "desk" tries to complete it
- **THEN** the completion is rejected with "loan has not been handed over"

### Requirement: Extending a loan
Before its end, a loan with a resource that is not returned or cancelled SHALL be extendable to a later end by its user or by holders of "Book for others". The extension SHALL be checked like a change of the end (see bookings, "Change a booking"), including conflicts and the booking rules of the resource. The total SHALL grow by the price of the added time at the loan's stored prices.

#### Scenario: Extension
- **GIVEN** "Camera" with price 10.00 per day is lent to "jdoe" Monday 10:00 to Wednesday 10:00 and it is Tuesday 12:00
- **WHEN** "jdoe" extends the loan to Thursday 10:00
- **THEN** the loan ends Thursday 10:00 and its total is 30.00

#### Scenario: Extension into a booking
- **GIVEN** "Camera" with 1 instance is lent to "jdoe" until Wednesday 10:00 and booked by "anna" Wednesday 12:00–14:00
- **WHEN** "jdoe" extends the loan to Thursday 10:00
- **THEN** the extension is rejected with "Camera is already booked Wednesday 12:00–14:00"

#### Scenario: Extension after the end
- **GIVEN** "jdoe" has a lent loan of "Camera" that ended an hour ago
- **WHEN** "jdoe" tries to extend it
- **THEN** the extension is rejected with "loan has ended"

### Requirement: Payment of an extension
An extension with an added amount above 0 SHALL be paid when it is saved; otherwise it SHALL be rejected and the end SHALL stay. The loan's user SHALL pay from the wallet or, if allowed, a budget, each covering the whole added amount. Holders of "Book for others" SHALL also record it as a manual payment with optional payment details, with or without the wallet balance. A loan charged to a budget SHALL be extended only with that budget, which SHALL cover the added amount like a booking.

#### Scenario: Extension paid from the wallet
- **GIVEN** "jdoe" has a loan with total 20.00 paid from the wallet and the wallet has balance 50.00
- **WHEN** "jdoe" extends the loan so that its total is 30.00 and pays from the wallet
- **THEN** the loan is "paid" with 30.00 from the wallet

#### Scenario: Wallet too low for the extension
- **GIVEN** "jdoe" has a loan with total 20.00 and the wallet has balance 5.00
- **WHEN** "jdoe" extends the loan so that its total is 30.00 and pays from the wallet
- **THEN** the extension is rejected with "wallet balance too low" and the loan keeps its end

#### Scenario: Extension paid manually
- **GIVEN** "jdoe" has a paid loan with total 20.00 and "desk" holds "Book for others"
- **WHEN** "desk" extends the loan so that its total is 30.00 and records a manual payment with payment details "Receipt 1043"
- **THEN** the loan is "paid" and shows the payment details "Receipt 1043"

### Requirement: Loans without a resource
Holders of "Book for others" SHALL create a loan without a resource for a user, with an interval, at least one free-text device and an optional price (≥ 0, at most 2 decimals; empty means free). It SHALL NOT be checked against conflicts, opening hours or booking rules and SHALL have no hand-over fields, feedback fields or late fee. It SHALL NOT be changed like a booking.

#### Scenario: Loan of a device not in Slotter
- **GIVEN** "desk" holds "Book for others"
- **WHEN** "desk" creates a loan without a resource for "jdoe" Monday 10:00 to Friday 10:00 with the device "Soldering iron" and price 5.00
- **THEN** the loan of "jdoe" shows "Soldering iron", total 5.00 and the state "reserved"

#### Scenario: Free loan
- **WHEN** "desk" creates a loan without a resource for "jdoe" with the device "Multimeter" and no price
- **THEN** the loan has total 0.00 and no payment status

#### Scenario: Without devices
- **WHEN** "desk" creates a loan without a resource for "jdoe" without devices
- **THEN** the loan is rejected with a message at the devices

### Requirement: Extending a loan without a resource
Before its end, holders of "Book for others" SHALL extend a loan without a resource that is not returned or cancelled, with an optional added amount (≥ 0, at most 2 decimals) that is paid like any extension (see "Payment of an extension").

#### Scenario: Extension with added amount
- **GIVEN** "jdoe" has a lent loan without a resource with total 5.00 until Friday 10:00
- **WHEN** "desk" extends it to Monday 10:00 with the added amount 2.00 and records a manual payment
- **THEN** the loan ends Monday 10:00 with total 7.00

### Requirement: Late fee settings
A lendable resource SHALL have a late fee setting, from its group unless overridden: none (default), a fixed amount (≥ 0, at most 2 decimals) per hour, day or week, or a factor (> 0, at most 2 decimals) of the loan price.

#### Scenario: Negative late fee
- **WHEN** a lendable resource is saved with a late fee of -1.00 per day
- **THEN** the save is rejected with a message at the late fee

### Requirement: Late fee on return
When an overdue loan is returned, the system SHALL add a late fee for the time from the end to the return: with a fixed amount, the amount times the started units of its unit; with a factor, the factor times the price of that time at the loan's stored prices, the time rounded up to the slot length of the resource. The returning staff member MAY waive it. The fee SHALL be part of the total and shown as "late fee".

#### Scenario: Fixed amount per day
- **GIVEN** "Camera" with the late fee 5.00 per day is lent to "jdoe" until Monday 10:00
- **WHEN** "desk" completes the loan Tuesday 12:00
- **THEN** the loan shows the late fee 10.00

#### Scenario: Factor of the loan price
- **GIVEN** "Camera" with price 10.00 per day, slot length 1 day and the late fee factor 1.5 is lent to "jdoe" until Monday 00:00
- **WHEN** "desk" completes the loan Monday 15:00
- **THEN** the loan shows the late fee 15.00

#### Scenario: Waived
- **GIVEN** "Camera" with the late fee 5.00 per day is lent to "jdoe" until Monday 10:00
- **WHEN** "desk" completes the loan Tuesday 12:00 and waives the late fee
- **THEN** the loan shows no late fee

#### Scenario: Returned in time
- **GIVEN** "Camera" with the late fee 5.00 per day is lent to "jdoe" until Monday 10:00
- **WHEN** "desk" completes the loan Monday 09:00
- **THEN** the loan shows no late fee

### Requirement: Late fee of a loan charged to a budget
For a loan charged to a budget, the late fee SHALL be charged to that budget, also beyond its amount.

#### Scenario: Late fee charged to the budget
- **GIVEN** "Camera" with the late fee 5.00 per day is lent to "jdoe" until Monday 10:00, charged to a budget with 1.00 left
- **WHEN** "desk" completes the loan Tuesday 12:00
- **THEN** the budget has -9.00 left

### Requirement: Overdue email
When a lent loan passes its end without being returned, the system SHALL send the email "loan overdue" once to the loan's user, naming the resource, the end and the late fee setting. It SHALL NOT be sent while email is disabled.

#### Scenario: Email at the end
- **GIVEN** "jdoe" has a lent loan of "Camera" until Monday 10:00
- **WHEN** it is Monday 10:05
- **THEN** "jdoe" has received one email "loan overdue" naming "Camera"

### Requirement: Loans in history and event log
Hand-over, change of devices, extension, return and late fee SHALL be recorded in the booking history with acting user and values. Hand-over and extension SHALL be recorded as "loan handed over" and "loan extended" in the event log.

#### Scenario: Hand-over in the history
- **WHEN** "desk" hands over the loan of "jdoe"
- **THEN** the booking has a history entry "handed over" by "desk" with the field values
