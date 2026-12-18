## MODIFIED Requirements

### Requirement: Rules checked when booking
Creating a booking SHALL check the booked resource with the resource rule check (access, self-booking, booking for others, slot boundary, minimum duration, opening hours, options) for the booking user and the user the booking is for. If it violates a rule, nothing SHALL be saved and every violation SHALL be reported with the resource name.

#### Scenario: One resource violates a rule
- **GIVEN** "jdoe" has no access to "Laser cutter"
- **WHEN** "jdoe" books "Laser cutter" for Monday 13:00–14:00
- **THEN** no booking is saved and "Laser cutter: no permission for this resource" is reported

### Requirement: Start not in the past
A booking SHALL be rejected if the slot that begins at its start has already ended at the current local time of the installation. The running slot SHALL be bookable.

#### Scenario: Start in an ended slot
- **GIVEN** "Laser cutter" has 30-minute slots and it is Monday 13:40
- **WHEN** "jdoe" books Monday 13:00–14:00
- **THEN** the booking is rejected with "start is in the past"

#### Scenario: Running slot
- **GIVEN** "Laser cutter" has 30-minute slots and it is Monday 13:40
- **WHEN** "jdoe" books Monday 13:30–14:00
- **THEN** the booking is saved

### Requirement: Price of a booking
For the booked resource the system SHALL store the price per hour (resource rules: resource price and selected values) and the name and price of each selected value at the time of booking. The total SHALL be the price per hour times the duration in hours, rounded to 2 decimals. Later price changes SHALL NOT change stored bookings.

#### Scenario: Price with material
- **GIVEN** "Prusa MK4" with price 1.00 and "PLA" 0.50 (adds)
- **WHEN** "jdoe" books it with "PLA" for 90 minutes
- **THEN** the booking shows 1.50 per hour and 2.25 in total

#### Scenario: Price changed later
- **GIVEN** the same booking
- **WHEN** an administrator changes the price of "PLA" to 0.80
- **THEN** the booking still shows 2.25

### Requirement: Change a booking
Holders of "Book for others" (`Administrator` included) SHALL change bookings until their end, for other users and for themselves: interval, resource, option values, note, attribute values and "send reminder". Other users SHALL NOT change bookings, also not their own. A change SHALL be checked like a new booking for the booking's user with the changing user as booking user, excluding the booking itself from conflicts; an unchanged start in the past SHALL be allowed. Prices SHALL be recomputed.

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

### Requirement: Booking history
Each booking SHALL keep a history entry when it is created, changed or cancelled. An entry SHALL store the time, the acting user and, for changes, the old and new value of each changed field (interval, resource with options, note, attributes, reminder). Entries SHALL NOT be edited; they SHALL be deleted only with the booking or when it is anonymized. A deleted acting user's entries SHALL remain without user.

#### Scenario: Note changed
- **GIVEN** a booking of "jdoe" with note "PLA"
- **WHEN** "assistant" changes the note to "PETG"
- **THEN** the booking has a history entry "changed" by "assistant" with field note, old value "PLA" and new value "PETG"

#### Scenario: Resource deleted
- **GIVEN** a booking of "anna" with "Laser cutter"
- **WHEN** "Laser cutter" is deleted
- **THEN** the booking and its history no longer exist

## REMOVED Requirements

### Requirement: Booking data
**Reason**: Its scenarios described several resources per booking.
**Migration**: See "Booking content".

### Requirement: Bookings of deleted resources and options
**Reason**: Its scenarios described several resources per booking.
**Migration**: See "Deleted resources and options".

### Requirement: Who may cancel
**Reason**: Its scenarios described several resources per booking.
**Migration**: See "Cancellation rights".

## ADDED Requirements

### Requirement: Booking content
A booking SHALL have the user it is for, the booking user, a start and an end (local wall-clock times, start inclusive, end exclusive), an optional note (at most 2000 characters), the values of the booking attributes (see booking-attributes), the time of creation, and exactly one booked resource with the selected option values.

#### Scenario: Two resources at the same time
- **WHEN** "jdoe" books "Prusa MK4" and then "Laser cutter" for Monday 13:00–14:00
- **THEN** two bookings exist for "jdoe", each with one resource

#### Scenario: Note too long
- **WHEN** a booking is saved with a note of 2001 characters
- **THEN** the booking is rejected with a message at the note

### Requirement: Deleted resources and options
Deleting a resource SHALL delete every booking of that resource. For bookings that have not ended and are not cancelled, the user SHALL get the cancellation email and the system SHALL record "booking cancelled". Deleting an option or value SHALL keep bookings with the stored value name and price.

#### Scenario: Booking of another resource stays
- **GIVEN** upcoming bookings of "anna" for "Prusa MK4" and for "Laser cutter" at the same time
- **WHEN** "Laser cutter" is deleted
- **THEN** the booking of "Prusa MK4" still exists and "anna" gets the cancellation email for "Laser cutter"

#### Scenario: Upcoming booking deleted
- **GIVEN** an upcoming booking of "jdoe" with "Laser cutter" only
- **WHEN** "Laser cutter" is deleted
- **THEN** the booking no longer exists and "jdoe" gets the cancellation email

#### Scenario: Value deleted
- **GIVEN** a booking with "Material: PETG"
- **WHEN** the value "PETG" is removed from "Material"
- **THEN** the booking still shows "PETG" with its stored price

### Requirement: Cancellation rights
The user a booking is for SHALL cancel it until the cancellation deadline of its resource (see resources) before the start; if the resource has no deadline, the user SHALL NOT cancel. Holders of "Book for others" SHALL cancel bookings for other users until their end. Holders of `Administrator` SHALL cancel any booking until its end.

#### Scenario: Within the deadline
- **GIVEN** "Laser cutter" with cancellation deadline 1440 minutes and a booking of "jdoe" for Wednesday 13:00
- **WHEN** "jdoe" cancels it Monday 12:00
- **THEN** the booking is cancelled

#### Scenario: Deadline passed
- **GIVEN** the same booking
- **WHEN** "jdoe" cancels it Tuesday 14:00
- **THEN** the cancellation is rejected with "cancellation was possible until Tuesday 13:00"

#### Scenario: Self-cancellation disabled
- **GIVEN** "Laser cutter" has no cancellation deadline
- **WHEN** "jdoe" cancels a booking of it
- **THEN** the cancellation is rejected with "this booking cannot be cancelled by you"

#### Scenario: Deadline of the booked resource
- **GIVEN** "jdoe" has bookings of "Prusa MK4" (deadline 60) and "Laser cutter" (deadline 1440) at the same time
- **WHEN** "jdoe" cancels both 120 minutes before the start
- **THEN** the booking of "Prusa MK4" is cancelled and the cancellation of "Laser cutter" is rejected

#### Scenario: Staff cancels after the deadline
- **GIVEN** "assistant" holds "Book for others" and "jdoe" has a booking starting in 30 minutes
- **WHEN** "assistant" cancels it
- **THEN** the booking is cancelled
