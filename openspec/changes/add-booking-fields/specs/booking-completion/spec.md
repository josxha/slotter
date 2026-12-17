## Purpose

Completing a booking after its end, with completion fields filled by the user the booking is for or by staff.

## ADDED Requirements

### Requirement: Complete bookings permission
The permission catalog SHALL contain "Complete bookings" in the category "Bookings". Holders SHALL complete bookings of all users and fill completion fields marked for staff.

#### Scenario: Without permission
- **GIVEN** "jdoe" holds "Book resources" but not "Complete bookings"
- **WHEN** "jdoe" opens the details page of an ended booking of "anna"
- **THEN** "Complete" is not offered

### Requirement: Completing a booking
From its end on, a booking that is not cancelled and does not belong to an event SHALL be completable once by holders of "Complete bookings", with the values of the completion fields marked for staff or both. The booking SHALL store the time and the acting user of the completion. Required fields SHALL be answered; otherwise completion SHALL be rejected with a message at the field.

#### Scenario: Device returned with a defect
- **GIVEN** "Camera" has the completion fields "Complete" (checkbox, staff) and "Defects" (text, both); "jdoe" had "Camera" until yesterday
- **WHEN** "desk" holds "Complete bookings" and completes the booking with "Complete" checked and "Defects" = "Scratch on lens"
- **THEN** the booking shows "completed" with "desk", "Complete: yes" and "Defects: Scratch on lens"

#### Scenario: Before the end
- **GIVEN** a booking of "Camera" that ends tomorrow
- **WHEN** "desk" tries to complete it
- **THEN** the completion is rejected with "booking has not ended"

### Requirement: Fields for the booking's user
From the end of the booking, the user the booking is for SHALL fill completion fields marked for the user or both on the details page, until the booking is completed. Holders of "Complete bookings" SHALL see these values when completing.

#### Scenario: Feedback by the user
- **GIVEN** "Laser cutter" has the completion field "Feedback" (text, user) and "jdoe" had a booking that ended an hour ago
- **WHEN** "jdoe" enters "Lens was dirty" on the details page
- **THEN** the details page shows "Feedback: Lens was dirty"

### Requirement: Completion in history and event log
Completing a booking and filling completion fields SHALL be recorded in the booking history with acting user and values, and completing SHALL be recorded as "booking completed" in the event log.

#### Scenario: History entry
- **WHEN** "desk" completes the booking of "jdoe"
- **THEN** the booking has a history entry "completed" by "desk" with the field values
