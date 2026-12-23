# booking-completion Specification

## Purpose

Feedback on the state of a resource after a booking, given by the user the booking is for, by staff, by both separately or by either of them, and completing the booking.

## Requirements

### Requirement: Complete bookings permission
The permission catalog SHALL contain "Complete bookings" in the category "Bookings". Holders SHALL complete bookings of all users and give the feedback marked for staff.

#### Scenario: Without permission
- **GIVEN** "jdoe" holds "Book resources" but not "Complete bookings"
- **WHEN** "jdoe" opens the details page of an ended booking of "anna"
- **THEN** "Complete" is not offered

### Requirement: Feedback fields
Feedback fields (see booking-fields, "Field definitions") describe the state of the resource after use, as free text, checkbox, select or a checklist of items such as the parts of a lent device. A `checklist` value SHALL be the set of checked items; unchecked items SHALL be shown as missing, so a checklist cannot be required. A field for "both" SHALL take two separate answers, one from the user the booking is for and one from staff; neither SHALL change the other.

#### Scenario: Checklist of parts
- **GIVEN** "Camera" has the feedback field "Parts returned" (checklist "Body", "Lens", "Charger"; staff)
- **WHEN** "desk" completes the booking of "jdoe" with "Body" and "Lens" checked
- **THEN** the booking shows "Parts returned: Body, Lens" and "Charger" as missing

#### Scenario: Separate answers
- **GIVEN** "Laser cutter" has the feedback field "Condition" (text, both) and "jdoe" entered "Lens was dirty"
- **WHEN** "desk" completes the booking with "Condition" = "Lens cleaned"
- **THEN** the booking shows "Condition" with "jdoe: Lens was dirty" and "desk: Lens cleaned"

### Requirement: Completing a booking
From its end on, a booking that is not cancelled SHALL be completable once by holders of "Complete bookings", with their answers to the feedback fields for staff, both or either. Bookings of events SHALL be completable too. The booking SHALL store the time and the acting user of the completion. Required fields SHALL be answered; otherwise completion SHALL be rejected with a message at the field.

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
From the end of the booking, the user the booking is for, for bookings of events the event's responsible user, SHALL give the feedback marked for the user, both or either on the details page, until the booking is completed. Holders of "Complete bookings" SHALL see this feedback when completing.

#### Scenario: Feedback by the user
- **GIVEN** "Laser cutter" has the feedback field "Feedback" (text, user) and "jdoe" had a booking that ended an hour ago
- **WHEN** "jdoe" enters "Lens was dirty" on the details page
- **THEN** the details page shows "Feedback: Lens was dirty"

### Requirement: Completion in history and event log
Completing a booking and giving feedback SHALL be recorded in the booking history with acting user and values, and completing SHALL be recorded as "booking completed" in the event log.

#### Scenario: History entry
- **WHEN** "desk" completes the booking of "jdoe"
- **THEN** the booking has a history entry "completed" by "desk" with the field values

### Requirement: Shared answers
A feedback field for "either" SHALL take one shared answer, given by the user the booking is for or by staff, and SHALL show who gave it. The user SHALL give or change it like feedback for the user and MAY leave it empty when it is required. Staff SHALL see the current answer when completing; staff MAY keep or change it, and the completion SHALL store the final answer. A required field for "either" SHALL be answered by either side before the booking can be completed.

#### Scenario: Shared answer kept
- **GIVEN** "Laser cutter" has the feedback field "Condition" (text, either) and "jdoe" entered "Lens was dirty"
- **WHEN** "desk" completes the booking with "Condition" = "Lens was dirty"
- **THEN** the booking shows "Condition" with "jdoe: Lens was dirty"

#### Scenario: Shared answer left to staff
- **GIVEN** "Laser cutter" has the required feedback field "Condition" (text, either) and "jdoe" had a booking that ended an hour ago
- **WHEN** "jdoe" saves the feedback without "Condition"
- **THEN** the feedback is saved

#### Scenario: Shared answer by staff
- **GIVEN** "Laser cutter" has the feedback field "Condition" (text, either) and "jdoe" had a booking that ended an hour ago
- **WHEN** "desk" completes the booking with "Condition" = "Lens cleaned"
- **THEN** the booking shows "Condition" with "desk: Lens cleaned"

#### Scenario: Shared answer changed by staff
- **GIVEN** "Laser cutter" has the feedback field "Condition" (text, either) and "jdoe" entered "Lens was dirty"
- **WHEN** "desk" completes the booking with "Condition" = "Lens cleaned"
- **THEN** the booking shows "Condition" with "desk: Lens cleaned"
- **AND** the history shows "Condition: Lens was dirty" by "jdoe" and "Condition: Lens cleaned" by "desk"
