# budgets-ui Specification

## Purpose

Pages to list, create, view and manage budgets and to review the bookings and registrations charged to a budget.

## Requirements

### Requirement: Budgets navigation entry
The navigation SHALL show "Budgets" under the heading "Budgets" to holders of "Create budgets" or "Manage budgets" and to users who own, are a member of or created at least one budget. Others SHALL NOT see the entry.

#### Scenario: Member without permission
- **GIVEN** "jdoe" holds no permission and is a member of "Drone prototype"
- **WHEN** "jdoe" opens `/`
- **THEN** the navigation has a "Budgets" entry

#### Scenario: Nothing to see
- **GIVEN** "ben" holds no permission and belongs to no budget
- **WHEN** "ben" opens `/`
- **THEN** the navigation has no "Budgets" entry

### Requirement: Budget list
`/budgets` SHALL list the budgets the user may view (see budgets, "Viewing a budget") with name, owner, period, amount and remaining amount, sorted by name. Budgets whose period ended SHALL be shown only with "show ended". A text search SHALL filter by name and owner. Holders of "Create budgets" or "Manage budgets" SHALL get "New budget".

#### Scenario: Ended budget hidden
- **GIVEN** "jdoe" is a member of "Drone prototype", which ended yesterday
- **WHEN** "jdoe" opens `/budgets`
- **THEN** "Drone prototype" is not listed until "jdoe" selects "show ended"

### Requirement: Budget form
`/budgets/new` and `/budgets/{id}/edit` SHALL offer name, description, owner and members (searching active users), amount, first and last day, the purpose setting ("required", "optional", "none") and "may be overdrawn". "May be overdrawn" SHALL be offered only to holders of "Allow budget overdrafts". `/budgets/{id}/edit` SHALL need "Manage budgets". After saving, the budget page SHALL open.

#### Scenario: Creator without overdraft permission
- **GIVEN** "assistant" holds "Create budgets" but not "Allow budget overdrafts"
- **WHEN** "assistant" opens `/budgets/new`
- **THEN** the form has no "may be overdrawn" field

#### Scenario: Edit without manage permission
- **GIVEN** a user who holds every permission but not "Manage budgets"
- **WHEN** the user opens `/budgets/1/edit`
- **THEN** the access denied page is shown

### Requirement: Budget page
`/budgets/{id}` SHALL show the budget's data, the used and reserved amount, the income and the remaining amount and whether it may be overdrawn; for owners, members and creators without "Manage budgets" read-only. Holders of "Manage budgets" SHALL get "Edit", "Delete" with confirmation and the history; the owner and the creator SHALL get the history.

#### Scenario: Overdrawn budget
- **GIVEN** "Drone prototype" with amount 500.00 has charges of 520.00 and may be overdrawn
- **WHEN** "prof" opens the budget page
- **THEN** the page shows used 520.00 and remaining -20.00

### Requirement: Charges on the budget page
The budget page SHALL list the charges the user may see, newest start first: start, user, booking with resource or event with name (each linking to its page), purpose, amount, "reserved" for waiting-list reservations and "cancelled" for released ones. It SHALL filter by user and by a first and last day of the start, and show the sum of the listed charges, without reserved and cancelled entries.

#### Scenario: Filter by user and time
- **GIVEN** "Drone prototype" has charges of "jdoe" in January and March and of "anna" in March
- **WHEN** "prof" filters the budget page by "jdoe" and March
- **THEN** only the March charge of "jdoe" is listed with its amount as sum

#### Scenario: Event registration listed
- **GIVEN** "jdoe" registered for "Laser cutter introduction" with fee 20.00 charged to "Drone prototype"
- **WHEN** "prof" opens the budget page
- **THEN** the charge lists "Laser cutter introduction", "jdoe" and 20.00

#### Scenario: Waiting-list reservation listed
- **GIVEN** "jdoe" waits for "Laser cutter introduction" with fee 20.00 reserved on "Drone prototype"
- **WHEN** "prof" opens the budget page
- **THEN** the entry lists "Laser cutter introduction", "jdoe", 20.00 and "reserved"

### Requirement: Events on the budget page
The charges of bookings of events on the budget SHALL show the event instead of a user. Owners, creators and holders of "Manage budgets" SHALL also see the paid fees of these events as entries marked "income", not counted in the sum of charges.

#### Scenario: Income listed
- **GIVEN** "Drone workshop" is on "Drone prototype" and the fee 30.00 of "jdoe" is paid
- **WHEN** "prof" opens the budget page
- **THEN** the list shows "Drone workshop", "jdoe", 30.00 and "income"

### Requirement: Localized budget pages
All texts of the budget pages SHALL be available in English and German.

#### Scenario: German budget page
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/budgets`
- **THEN** all labels are German
