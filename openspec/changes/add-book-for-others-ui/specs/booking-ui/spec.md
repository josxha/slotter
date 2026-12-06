## ADDED Requirements

### Requirement: Book for another user
For holders of "book for others" and administrators, the booking page SHALL show a field "Book for" that searches active users; empty SHALL mean the signed-in user. Choosing a user SHALL restart the booking at the resources and offer the resources, option values and start times that may be booked for that user. The booking SHALL be saved for that user.

#### Scenario: Staff book for a member
- **GIVEN** "assistant" holds "book resources" and "book for others", and "Laser cutter" is bookable only by role "Laser", which "jdoe" holds and "assistant" does not
- **WHEN** "assistant" chooses "jdoe" in "Book for"
- **THEN** "Laser cutter" is offered with the start times of the opening hours that apply to "jdoe", and the saved booking is for "jdoe"

#### Scenario: Without book for others
- **GIVEN** "jdoe" holds "book resources" but not "book for others"
- **WHEN** "jdoe" opens `/book`
- **THEN** no "Book for" field is shown
