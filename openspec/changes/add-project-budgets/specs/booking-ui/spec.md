## MODIFIED Requirements

### Requirement: Payment status on booking pages
The details page and the views "My bookings" and "All bookings" SHALL show the payment status of bookings that have one, with the project for "paid via <project>". The details page SHALL offer "Mark as paid" or "Mark as not paid" to holders of "Book for others" for bookings not charged to a project. "All bookings" SHALL filter by payment status: all, paid, not paid, paid via a project.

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
- **WHEN** "desk" filters "All bookings" by "paid via a project"
- **THEN** only the charged booking is listed with "paid via Drone prototype"

## ADDED Requirements

### Requirement: Payment choice on the booking page
If the total is above 0 and the user the booking is for may charge at least one project for its time (see projects, "Who may charge a project"), the details step SHALL ask for the required "Payment", without a preselected choice: "Pay yourself" or one of these projects with its remaining budget. With a project chosen, it SHALL ask for "Purpose" (see projects, "Purpose of a charge"). Without such a project, the field SHALL NOT be shown and the user pays themselves.

#### Scenario: Charge a booking
- **GIVEN** "jdoe" is a member of "Drone prototype" with 400.00 remaining and "Laser cutter" costs 12.00 for the chosen time
- **WHEN** "jdoe" chooses "Drone prototype" in "Payment", enters the purpose "Print prototype" and saves
- **THEN** the details page of the booking shows "paid via Drone prototype" and "Print prototype"

#### Scenario: Pay yourself
- **GIVEN** "jdoe" is a member of "Drone prototype"
- **WHEN** "jdoe" chooses "Pay yourself" in "Payment" for a booking with total 12.00 and saves
- **THEN** the details page of the booking shows "not paid"

#### Scenario: No project available
- **GIVEN** "anna" belongs to no project
- **WHEN** "anna" reaches the details step of a booking with total 12.00
- **THEN** no "Payment" field is shown

### Requirement: Projects without enough budget
A project whose remaining budget is below the booking's total and that may not be overdrawn SHALL be listed in "Payment" but SHALL NOT be selectable, with "no budget left" if nothing remains, otherwise "only <amount> left".

#### Scenario: Budget used up
- **GIVEN** "jdoe" is a member of "Drone prototype", which has 0.00 remaining, runs until next month and may not be overdrawn
- **WHEN** "jdoe" reaches the details step of a booking with total 12.00
- **THEN** "Payment" lists "Drone prototype" with "no budget left" and it cannot be chosen

### Requirement: Project in the staff edit form
`/bookings/{id}/edit` SHALL offer "Payment" ("Pay yourself" and the projects the booking's user may charge for its time, plus the current project) and "Purpose", so that staff can set, change or remove the charge. The live check SHALL include the budget.

#### Scenario: Remove a charge
- **GIVEN** a booking of "jdoe" charged to "Drone prototype"
- **WHEN** "assistant" chooses "Pay yourself" in "Payment" in the edit form and saves
- **THEN** the booking is no longer charged and shows "not paid"
