## MODIFIED Requirements

### Requirement: Budget page
`/budgets/{id}` SHALL show the budget's data, the used amount, the income and the remaining amount and whether it may be overdrawn; for owners, members and creators without "Manage budgets" read-only. Holders of "Manage budgets" SHALL get "Edit", "Delete" with confirmation and the history; the owner and the creator SHALL get the history.

#### Scenario: Overdrawn budget
- **GIVEN** "Drone prototype" with amount 500.00 has charges of 520.00 and may be overdrawn
- **WHEN** "prof" opens the budget page
- **THEN** the page shows used 520.00 and remaining -20.00

### Requirement: Charges on the budget page
The budget page SHALL list the charges the user may see, newest start first: start, user, booking with resource or event with name (each linking to its page), purpose, amount and "cancelled" for released ones. It SHALL filter by user and by a first and last day of the start, and show the sum of the listed charges, without cancelled entries.

#### Scenario: Filter by user and time
- **GIVEN** "Drone prototype" has charges of "jdoe" in January and March and of "anna" in March
- **WHEN** "prof" filters the budget page by "jdoe" and March
- **THEN** only the March charge of "jdoe" is listed with its amount as sum

#### Scenario: Event registration listed
- **GIVEN** "jdoe" registered for "Laser cutter introduction" with fee 20.00 charged to "Drone prototype"
- **WHEN** "prof" opens the budget page
- **THEN** the charge lists "Laser cutter introduction", "jdoe" and 20.00

#### Scenario: Waiting-list reservation listed
- **GIVEN** "jdoe" is on the waiting list of "Laser cutter introduction" with fee 20.00 and is a member of "Drone prototype"
- **WHEN** "prof" opens the budget page
- **THEN** no entry lists "Laser cutter introduction" and "jdoe"
