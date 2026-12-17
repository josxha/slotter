## MODIFIED Requirements

### Requirement: Navigation entry and page access
Users holding "Book resources" or "Book for others" SHALL see the navigation entry "Book" leading to `/book`. Other users SHALL NOT see the entry and SHALL get "access denied" on `/book`.

#### Scenario: User without booking permission
- **GIVEN** a user who holds every permission but not "Book resources" and "Book for others"
- **WHEN** the user opens `/book`
- **THEN** the access denied page is shown
- **AND** the navigation has no "Book" entry

### Requirement: Cancel and edit from the details page
The details page SHALL show "Cancel" with a confirmation dialog (stating the deadline for own bookings) and "Edit", opening the booking form at `/bookings/{id}/edit`, only when the user may cancel or change the booking.

#### Scenario: Own booking
- **GIVEN** "jdoe" opens the details of an own booking within the cancellation deadline
- **THEN** "Cancel" is shown and "Edit" is not

#### Scenario: Own booking of staff
- **GIVEN** "assistant" holds "Book for others"
- **AND** a booking of "assistant"
- **WHEN** "assistant" opens its details page
- **THEN** "Edit" is shown
