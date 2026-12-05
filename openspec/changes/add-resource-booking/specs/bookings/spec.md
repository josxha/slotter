# Spec Delta

## ADDED Requirements

### Requirement: Booking data
A booking SHALL have the user it is for, the booking user, a start and an end (local wall-clock times, start inclusive, end exclusive), an optional note (at most 2000 characters), the time of creation and one or more booked resources, each at most once. Each booked resource SHALL have the selected option values. All booked resources SHALL share the interval.

#### Scenario: Two resources in one booking
- **WHEN** "jdoe" books "Prusa MK4" with "Material: PLA" and "Laser cutter" for Monday 13:00–14:00
- **THEN** one booking exists for "jdoe" with both resources, "PLA" on "Prusa MK4" and no value on "Laser cutter"

#### Scenario: Same resource twice
- **WHEN** a booking lists "Prusa MK4" twice
- **THEN** the booking is rejected with the message that the resource is selected twice

#### Scenario: Note too long
- **WHEN** a booking is saved with a note of 2001 characters
- **THEN** the booking is rejected with a message at the note

### Requirement: Rules checked when booking
Creating a booking SHALL check every booked resource with the resource rule check (access, self-booking, booking for others, slot boundary, minimum duration, opening hours, options) for the booking user and the user the booking is for. If any resource violates a rule, nothing SHALL be saved and every violation SHALL be reported with the resource name.

#### Scenario: One resource violates a rule
- **GIVEN** "jdoe" has access to "Prusa MK4" but not to "Laser cutter"
- **WHEN** "jdoe" books both for Monday 13:00–14:00
- **THEN** no booking is saved and "Laser cutter: no permission for this resource" is reported

### Requirement: Start not in the past
A booking SHALL be rejected if its start lies before the current local time of the installation.

#### Scenario: Start in the past
- **GIVEN** it is Monday 13:10
- **WHEN** "jdoe" books Monday 13:00–14:00
- **THEN** the booking is rejected with "start is in the past"

### Requirement: Instances limit concurrent bookings
At every moment of the interval, the number of bookings of a resource that overlap it, including the new one, SHALL NOT exceed the resource's number of instances. Two intervals SHALL overlap if each starts before the other ends; adjacent bookings SHALL NOT overlap. A violation SHALL name the resource and the time range of the conflicting bookings.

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

#### Scenario: Concurrent requests for the last instance
- **GIVEN** "Laser cutter" with 1 instance is free Monday 13:00–14:00
- **WHEN** "jdoe" and "anna" save a booking for that interval at the same time
- **THEN** exactly one booking is saved and the other request reports the conflict

### Requirement: Terms of use
If `Bookings:TermsUrl` is set, a booking SHALL be rejected unless the booking user accepted the terms of use for this booking; the time of acceptance SHALL be stored with the booking. If it is not set, no acceptance SHALL be asked for.

#### Scenario: Terms not accepted
- **GIVEN** `Bookings:TermsUrl` is `https://example.org/lab-rules`
- **WHEN** "jdoe" books without accepting the terms
- **THEN** the booking is rejected with a message at the terms

#### Scenario: No terms configured
- **GIVEN** `Bookings:TermsUrl` is empty
- **WHEN** "jdoe" books
- **THEN** the booking is saved without an acceptance time

### Requirement: Price of a booking
For each booked resource the system SHALL store the price per hour (resource rules: resource price and selected values) and the name and price of each selected value at the time of booking. The price of a booked resource SHALL be its price per hour times the duration in hours, rounded to 2 decimals; the total SHALL be the sum. Later price changes SHALL NOT change stored bookings.

#### Scenario: Price with material
- **GIVEN** "Prusa MK4" with price 1.00 and "PLA" 0.50 (adds)
- **WHEN** "jdoe" books it with "PLA" for 90 minutes
- **THEN** the booking shows 1.50 per hour and 2.25 in total

#### Scenario: Price changed later
- **GIVEN** the same booking
- **WHEN** an administrator changes the price of "PLA" to 0.80
- **THEN** the booking still shows 2.25

### Requirement: Booking events
The system SHALL record event "booking created" in the event log with the booking user, the user the booking is for, the resource names and the interval.

#### Scenario: Log a booking for oneself
- **WHEN** "jdoe" books "Laser cutter" Monday 13:00–14:00
- **THEN** the event log contains an entry naming "jdoe", "Laser cutter" and the interval

### Requirement: Bookings of deleted resources and options
Deleting a resource SHALL delete every booking item of that resource and every booking that has no item left. Deleting an option or value SHALL keep bookings with the stored value name and price.

#### Scenario: Resource of a two-resource booking deleted
- **GIVEN** a booking with "Prusa MK4" and "Laser cutter"
- **WHEN** "Laser cutter" is deleted
- **THEN** the booking still exists with "Prusa MK4" only

#### Scenario: Value deleted
- **GIVEN** a booking with "Material: PETG"
- **WHEN** the value "PETG" is removed from "Material"
- **THEN** the booking still shows "PETG" with its stored price

### Requirement: Bookings of deleted accounts
When an account is deleted with "delete owned data", the system SHALL delete all bookings for that user. With "keep owned data", the bookings SHALL remain without a user and SHALL show "deleted user". Bookings the deleted user made for others SHALL remain without a booking user.

#### Scenario: Keep bookings
- **GIVEN** "ben" has a booking for "Laser cutter"
- **WHEN** an administrator deletes "ben" and keeps owned data
- **THEN** the booking still blocks "Laser cutter" and shows "deleted user"

#### Scenario: Delete bookings
- **GIVEN** the same booking
- **WHEN** an administrator deletes "ben" and deletes owned data
- **THEN** the booking no longer exists
