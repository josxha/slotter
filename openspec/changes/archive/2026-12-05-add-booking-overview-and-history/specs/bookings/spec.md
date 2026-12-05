## ADDED Requirements

### Requirement: View bookings permission
The system SHALL define the permission "View bookings". Holders and holders of `Administrator` SHALL list all bookings and open every booking. Other users SHALL open only bookings that are for them; for other bookings, also bookings they made for others, they SHALL get "not found". "Book for others" SHALL NOT grant viewing.

#### Scenario: Staff without view permission
- **GIVEN** "assistant" holds "book for others" but not "View bookings", and "anna" booked for herself
- **WHEN** "assistant" opens the booking of "anna"
- **THEN** "not found" is shown

#### Scenario: Booking made for another user
- **GIVEN** "assistant" holds "book for others" and booked for "jdoe"
- **WHEN** "assistant" opens that booking
- **THEN** "not found" is shown

#### Scenario: Viewer
- **GIVEN** "desk" holds "View bookings"
- **WHEN** "desk" opens the booking of "anna"
- **THEN** the details are shown

### Requirement: Booking history
Each booking SHALL keep an entry per event: created, changed, cancelled and resource removed by deleting a resource. An entry SHALL store the time, the acting user and, for changes, the old and new value of each changed field (interval, resources with option values, note, attribute values, reminder). Entries SHALL NOT be edited or deleted except together with the booking. When the acting user's account is deleted, the entry SHALL remain without user.

#### Scenario: Note changed
- **GIVEN** a booking of "jdoe" with note "PLA"
- **WHEN** "assistant" changes the note to "PETG"
- **THEN** the booking has a history entry "changed" by "assistant" with field note, old value "PLA" and new value "PETG"

#### Scenario: Resource deleted
- **GIVEN** a booking of "anna" with "Prusa MK4" and "Laser cutter"
- **WHEN** "Laser cutter" is deleted
- **THEN** the booking has a history entry "changed" with field resources, old value both resources and new value "Prusa MK4"
