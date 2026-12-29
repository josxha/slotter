# Spec Delta

## MODIFIED Requirements

### Requirement: Complete bookings permission
The permission catalog SHALL contain "Complete bookings" in the category "Bookings". Holders SHALL complete bookings of all users, give the feedback marked for staff and hand over loans (see lending).

#### Scenario: Without permission
- **GIVEN** "jdoe" holds "Book resources" but not "Complete bookings"
- **WHEN** "jdoe" opens the details page of an ended booking of "anna"
- **THEN** "Complete" is not offered

### Requirement: Completing a booking
From its end on, a booking that is not cancelled SHALL be completable once by holders of "Complete bookings", with their answers to the feedback fields for staff, both or either; a loan SHALL be completable from its hand-over on (see lending, "Returning a loan"). Bookings of events SHALL be completable too. The booking SHALL store the time and the acting user of the completion. Required fields SHALL be answered; otherwise completion SHALL be rejected with a message at the field.

#### Scenario: Device returned with a defect
- **GIVEN** "Camera" has the feedback fields "Complete" (checkbox, staff) and "Defects" (text, staff); "jdoe" had "Camera" until yesterday
- **WHEN** "desk" holds "Complete bookings" and completes the booking with "Complete" checked and "Defects" = "Scratch on lens"
- **THEN** the booking shows "completed" with "desk", "Complete: yes" and "Defects: Scratch on lens"

#### Scenario: Before the end
- **GIVEN** a booking of "Camera" that ends tomorrow
- **WHEN** "desk" tries to complete it
- **THEN** the completion is rejected with "booking has not ended"

#### Scenario: Event booking
- **GIVEN** the event "Laser cutter introduction" ended yesterday, responsible "assistant", using "Laser cutter" with the feedback field "Condition" (text, both)
- **WHEN** "assistant" enters "Fine" and "desk" completes the booking with "Condition" = "Checked"
- **THEN** the event's booking shows "Condition" with "assistant: Fine" and "desk: Checked"

### Requirement: Feedback by the booking's user
From the end of the booking, for a loan from its hand-over, the user the booking is for, for bookings of events the event's responsible user, SHALL give the feedback marked for the user, both or either on the details page, until the booking is completed. Holders of "Complete bookings" SHALL see this feedback when completing.

#### Scenario: Feedback by the user
- **GIVEN** "Laser cutter" has the feedback field "Feedback" (text, user) and "jdoe" had a booking that ended an hour ago
- **WHEN** "jdoe" enters "Lens was dirty" on the details page
- **THEN** the details page shows "Feedback: Lens was dirty"

#### Scenario: Feedback during a loan
- **GIVEN** "Camera" has the feedback field "Feedback" (text, user) and "jdoe" has a lent loan of "Camera" until Friday
- **WHEN** "jdoe" enters "Battery weak" on the details page
- **THEN** the details page shows "Feedback: Battery weak"
