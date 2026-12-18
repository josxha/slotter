## ADDED Requirements

### Requirement: Completion and feedback on the details page
The details page SHALL show the answers to fields asked when booking with the booking attributes and the feedback in its own section. Holders of "Complete bookings" SHALL complete a booking from its end on in a "Complete" dialog with the feedback fields for staff or both and the user's feedback. The booking's user SHALL give feedback in a form on the page until the booking is completed (see booking-completion).

#### Scenario: Complete in the dialog
- **GIVEN** "Camera" has the feedback field "Parts returned" (checklist "Body", "Lens", "Charger"; staff) and "jdoe" had a booking that ended an hour ago
- **WHEN** "desk" completes it on the details page with "Body" and "Lens" checked
- **THEN** the details page shows "Parts returned" with "Body, Lens" and "Charger" as missing

#### Scenario: Feedback form
- **GIVEN** "Laser cutter" has the feedback field "Condition" (text, both) and "jdoe" had a booking that ended an hour ago
- **WHEN** "jdoe" enters "Lens was dirty" for "Condition" on the details page and saves
- **THEN** "desk" sees "jdoe: Lens was dirty" for "Condition" in the "Complete" dialog
