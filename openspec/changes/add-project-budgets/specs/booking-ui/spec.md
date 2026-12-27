## MODIFIED Requirements

### Requirement: Payment status on booking pages
The details page and the views "My bookings" and "All bookings" SHALL show the payment status of bookings that have one, and "charged to <project>" for charged bookings. The details page SHALL offer "Mark as paid" or "Mark as not paid" to holders of "Book for others". "All bookings" SHALL filter by payment status: all, paid, not paid, charged to a project.

#### Scenario: Filter not paid
- **GIVEN** "desk" holds "View bookings"; one booking with total 12.00 is paid and one is not
- **WHEN** "desk" filters "All bookings" by "not paid"
- **THEN** only the unpaid booking is listed

#### Scenario: Payment status of an own booking
- **GIVEN** "jdoe" has a paid booking
- **WHEN** "jdoe" opens `/bookings`
- **THEN** the booking shows "paid"

#### Scenario: Filter charged bookings
- **GIVEN** "desk" holds "View bookings"; one booking is charged to "Drone prototype" and one is not paid
- **WHEN** "desk" filters "All bookings" by "charged to a project"
- **THEN** only the charged booking is listed with "charged to Drone prototype"

## ADDED Requirements

### Requirement: Project on the booking page
If the total is above 0 and the user the booking is for may charge at least one project for its start (see projects, "Who may charge a project"), the details step SHALL offer "Charge to project" with these projects and their remaining budget, empty by default. With a project chosen, it SHALL ask for the required "Purpose" and show a budget violation before saving.

#### Scenario: Charge a booking
- **GIVEN** "jdoe" is a member of "Drone prototype" with 400.00 remaining and "Laser cutter" costs 12.00 for the chosen time
- **WHEN** "jdoe" chooses "Drone prototype" in "Charge to project", enters the purpose "Print prototype" and saves
- **THEN** the details page of the booking shows "charged to Drone prototype" and "Print prototype"

#### Scenario: No project available
- **GIVEN** "anna" belongs to no project
- **WHEN** "anna" reaches the details step of a booking with total 12.00
- **THEN** no "Charge to project" field is shown

### Requirement: Project in the staff edit form
`/bookings/{id}/edit` SHALL offer "Charge to project" and "Purpose" with the projects the booking's user may charge for its start and the current project, if any, so that staff can set, change or remove the charge. The live check SHALL include the budget.

#### Scenario: Remove a charge
- **GIVEN** a booking of "jdoe" charged to "Drone prototype"
- **WHEN** "assistant" empties "Charge to project" in the edit form and saves
- **THEN** the booking is no longer charged and shows "not paid"
