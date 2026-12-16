## MODIFIED Requirements

### Requirement: Who may cancel
The user a booking is for SHALL cancel it until the cancellation deadline of its resources (see resources) before the start; if a resource has no deadline, the user SHALL NOT cancel. Holders of "Book for others" SHALL cancel bookings for other users until their end. Holders of `Administrator` SHALL cancel any booking until its end.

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

#### Scenario: Several resources
- **GIVEN** a booking of "Prusa MK4" (deadline 60) and "Laser cutter" (deadline 1440)
- **WHEN** "jdoe" cancels 120 minutes before the start
- **THEN** the cancellation is rejected, because the longest deadline applies

#### Scenario: Staff cancels after the deadline
- **GIVEN** "assistant" holds "Book for others" and "jdoe" has a booking starting in 30 minutes
- **WHEN** "assistant" cancels it
- **THEN** the booking is cancelled

### Requirement: Change a booking
Holders of "Book for others" (`Administrator` included) SHALL change bookings for other users until their end: interval, resources, option values, note, attribute values and "send reminder". Nobody SHALL change a booking for themselves. A change SHALL be checked like a new booking for the booking's user with the changing user as booking user, excluding the booking itself from conflicts; an unchanged start in the past SHALL be allowed. Prices SHALL be recomputed.

#### Scenario: Own booking
- **GIVEN** "jdoe" holds "Book resources" and has a booking
- **WHEN** "jdoe" tries to change it
- **THEN** the change is rejected with "own bookings cannot be changed; cancel and book again"

#### Scenario: Staff extends a running booking
- **GIVEN** "assistant" holds "Book for others"; "jdoe" has "Prusa MK4" Monday 13:00–15:00 and it is Monday 14:00
- **WHEN** "assistant" changes the end to 16:00 and "Prusa MK4" is free until 16:00
- **THEN** the booking ends at 16:00 and the price is recomputed

#### Scenario: Change into a conflict
- **GIVEN** "Laser cutter" with 1 instance is also booked by "anna" Monday 15:00–16:00
- **WHEN** "assistant" changes the booking of "jdoe" to Monday 14:00–15:30
- **THEN** the change is rejected with "Laser cutter is already booked 15:00–16:00"

### Requirement: View bookings permission
The system SHALL define the permission "View bookings". Holders and holders of `Administrator` SHALL list all bookings and open every booking. Other users SHALL open only bookings that are for them; for other bookings, also bookings they made for others, they SHALL get "not found". "Book for others" SHALL NOT grant viewing.

#### Scenario: Staff without view permission
- **GIVEN** "assistant" holds "Book for others" but not "View bookings", and "anna" booked for herself
- **WHEN** "assistant" opens the booking of "anna"
- **THEN** "not found" is shown

#### Scenario: Booking made for another user
- **GIVEN** "assistant" holds "Book for others" and booked for "jdoe"
- **WHEN** "assistant" opens that booking
- **THEN** "not found" is shown

#### Scenario: Viewer
- **GIVEN** "desk" holds "View bookings"
- **WHEN** "desk" opens the booking of "anna"
- **THEN** the details are shown

### Requirement: Booking history
Each booking SHALL keep a history entry when it is created, changed, cancelled or loses a resource because the resource is deleted. An entry SHALL store the time, the acting user and, for changes, the old and new value of each changed field (interval, resources with options, note, attributes, reminder). Entries SHALL NOT be edited; they SHALL be deleted only with the booking or when it is anonymized. A deleted acting user's entries SHALL remain without user.

#### Scenario: Note changed
- **GIVEN** a booking of "jdoe" with note "PLA"
- **WHEN** "assistant" changes the note to "PETG"
- **THEN** the booking has a history entry "changed" by "assistant" with field note, old value "PLA" and new value "PETG"

#### Scenario: Resource deleted
- **GIVEN** a booking of "anna" with "Prusa MK4" and "Laser cutter"
- **WHEN** "Laser cutter" is deleted
- **THEN** the booking has a history entry "changed" with field resources, old value both resources and new value "Prusa MK4"

