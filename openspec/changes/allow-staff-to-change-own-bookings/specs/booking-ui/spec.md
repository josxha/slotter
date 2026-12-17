## MODIFIED Requirements

### Requirement: Cancel and edit from the details page
The details page SHALL show "Cancel" with a confirmation dialog (stating the deadline for own bookings) and "Edit", opening the booking form at `/bookings/{id}/edit`, only when the user may cancel or change the booking.

#### Scenario: Own booking
- **GIVEN** "jdoe" opens the details of an own booking within the cancellation deadline
- **THEN** "Cancel" is shown and "Edit" is not

#### Scenario: Own booking of staff
- **GIVEN** "assistant" holds "Book for others" and "Book resources"
- **AND** a booking of "assistant"
- **WHEN** "assistant" opens its details page
- **THEN** "Edit" is shown
