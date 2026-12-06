## MODIFIED Requirements

### Requirement: Bookings of deleted accounts
When an account is deleted, its bookings that have not started SHALL be deleted. With "delete owned data", the system SHALL delete all bookings for that user. With "keep owned data", started and past bookings SHALL remain anonymized: without user, note, attribute values and history, showing "deleted user". Bookings the deleted user made for others SHALL remain without a booking user. Bookings of events SHALL always remain.

#### Scenario: Keep bookings
- **GIVEN** "ben" has a past booking for "Laser cutter" with note "PLA"
- **WHEN** an administrator deletes "ben" and keeps owned data
- **THEN** the booking still exists for "Laser cutter", shows "deleted user" and has no note and no history

#### Scenario: Upcoming booking
- **GIVEN** "ben" has a booking for "Laser cutter" tomorrow
- **WHEN** an administrator deletes "ben" and keeps owned data
- **THEN** the booking no longer exists and "Laser cutter" is free

#### Scenario: Delete bookings
- **GIVEN** the same booking
- **WHEN** an administrator deletes "ben" and deletes owned data
- **THEN** the booking no longer exists

### Requirement: Booking history
Each booking SHALL keep an entry per event: created, changed, cancelled and resource removed by deleting a resource. An entry SHALL store the time, the acting user and, for changes, the old and new value of each changed field (interval, resources with options, note, attributes, reminder). Entries SHALL NOT be edited; they SHALL be deleted only with the booking or when it is anonymized. A deleted acting user's entries SHALL remain without user.

#### Scenario: Note changed
- **GIVEN** a booking of "jdoe" with note "PLA"
- **WHEN** "assistant" changes the note to "PETG"
- **THEN** the booking has a history entry "changed" by "assistant" with field note, old value "PLA" and new value "PETG"

#### Scenario: Resource deleted
- **GIVEN** a booking of "anna" with "Prusa MK4" and "Laser cutter"
- **WHEN** "Laser cutter" is deleted
- **THEN** the booking has a history entry "changed" with field resources, old value both resources and new value "Prusa MK4"
