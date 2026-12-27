# Spec Delta

## Purpose

Pages to list, create, view and manage projects and to review the bookings and registrations charged to a project.

## ADDED Requirements

### Requirement: Projects navigation entry
The navigation SHALL show "Projects" under the heading "Projects" to holders of "Create projects" or "Manage projects" and to users who own, are a member of or created at least one project. Others SHALL NOT see the entry.

#### Scenario: Member without permission
- **GIVEN** "jdoe" holds no permission and is a member of "Drone prototype"
- **WHEN** "jdoe" opens `/`
- **THEN** the navigation has a "Projects" entry

#### Scenario: Nothing to see
- **GIVEN** "ben" holds no permission and belongs to no project
- **WHEN** "ben" opens `/`
- **THEN** the navigation has no "Projects" entry

### Requirement: Project list
`/projects` SHALL list the projects the user may view (see projects, "Viewing a project") with name, owner, period, budget and remaining budget, sorted by name. Projects whose period ended SHALL be shown only with "show ended". A text search SHALL filter by name and owner. Holders of "Create projects" or "Manage projects" SHALL get "New project".

#### Scenario: Ended project hidden
- **GIVEN** "jdoe" is a member of "Drone prototype", which ended yesterday
- **WHEN** "jdoe" opens `/projects`
- **THEN** "Drone prototype" is not listed until "jdoe" selects "show ended"

### Requirement: Project form
`/projects/new` and `/projects/{id}/edit` SHALL offer name, description, owner and members (searching active users), budget, first and last day, the purpose setting ("required", "optional", "none") and "may be overdrawn". "May be overdrawn" SHALL be offered only to holders of "Allow project overdrafts". `/projects/{id}/edit` SHALL need "Manage projects". After saving, the project page SHALL open.

#### Scenario: Creator without overdraft permission
- **GIVEN** "assistant" holds "Create projects" but not "Allow project overdrafts"
- **WHEN** "assistant" opens `/projects/new`
- **THEN** the form has no "may be overdrawn" field

#### Scenario: Edit without manage permission
- **GIVEN** a user who holds every permission but not "Manage projects"
- **WHEN** the user opens `/projects/1/edit`
- **THEN** the access denied page is shown

### Requirement: Project page
`/projects/{id}` SHALL show the project's data, the used and reserved budget, the income and the remaining budget and whether it may be overdrawn; for owners, members and creators without "Manage projects" read-only. Holders of "Manage projects" SHALL get "Edit", "Delete" with confirmation and the history; the owner and the creator SHALL get the history.

#### Scenario: Overdrawn project
- **GIVEN** "Drone prototype" with budget 500.00 has charges of 520.00 and may be overdrawn
- **WHEN** "prof" opens the project page
- **THEN** the page shows used 520.00 and remaining -20.00

### Requirement: Charges on the project page
The project page SHALL list the charges the user may see, newest start first: start, user, booking with resource or event with name (each linking to its page), purpose, amount, "reserved" for waiting-list reservations and "cancelled" for released ones. It SHALL filter by user and by a first and last day of the start, and show the sum of the listed charges, without reserved and cancelled entries.

#### Scenario: Filter by user and time
- **GIVEN** "Drone prototype" has charges of "jdoe" in January and March and of "anna" in March
- **WHEN** "prof" filters the project page by "jdoe" and March
- **THEN** only the March charge of "jdoe" is listed with its amount as sum

#### Scenario: Event registration listed
- **GIVEN** "jdoe" registered for "Laser cutter introduction" with fee 20.00 charged to "Drone prototype"
- **WHEN** "prof" opens the project page
- **THEN** the charge lists "Laser cutter introduction", "jdoe" and 20.00

#### Scenario: Waiting-list reservation listed
- **GIVEN** "jdoe" waits for "Laser cutter introduction" with fee 20.00 reserved on "Drone prototype"
- **WHEN** "prof" opens the project page
- **THEN** the entry lists "Laser cutter introduction", "jdoe", 20.00 and "reserved"

### Requirement: Events on the project page
The charges of bookings of events on the project SHALL show the event instead of a user. Owners, creators and holders of "Manage projects" SHALL also see the paid fees of these events as entries marked "income", not counted in the sum of charges.

#### Scenario: Income listed
- **GIVEN** "Drone workshop" is on "Drone prototype" and the fee 30.00 of "jdoe" is paid
- **WHEN** "prof" opens the project page
- **THEN** the list shows "Drone workshop", "jdoe", 30.00 and "income"

### Requirement: Localized project pages
All texts of the project pages SHALL be available in English and German.

#### Scenario: German project page
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/projects`
- **THEN** all labels are German
