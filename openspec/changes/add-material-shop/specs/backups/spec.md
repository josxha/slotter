## MODIFIED Requirements

### Requirement: Backup sections
A backup SHALL hold one or more of these sections: resources (with groups, options, opening hours and booking fields), roles (with permissions), users (with attributes, role memberships and external sign-in links), bookings (with history, field answers and payments), blocks, events (with registrations, questions and history), announcements, materials (with stock history, sales and stocktakings), event log. Every kind of stored data SHALL belong to a section.

#### Scenario: Selected sections only
- **WHEN** a backup of the sections resources and roles is created
- **THEN** the backup contains these two sections and no users or bookings

### Requirement: Section dependencies
Selecting a section SHALL also select the sections its records refer to: resources need roles; users need roles; bookings need users and resources; blocks need resources; events need users and resources; announcements need roles; materials need users. This SHALL apply when creating and when restoring.

#### Scenario: Bookings pull in users and resources
- **WHEN** a backup of the section bookings is created
- **THEN** the backup contains the sections bookings, users, resources and roles

### Requirement: Record matching
A restore SHALL match each record to an existing record: by its ID if the backup is from the same instance; otherwise by an earlier restore of the same record; otherwise users by email or external sign-in, roles, resources, resource groups, options and opening hours by name (case-insensitive). An open stocktaking SHALL always match the open one in the system, if there is one. Unmatched records SHALL be new. Restoring the same backup twice SHALL NOT create duplicates.

#### Scenario: Restore into another instance twice
- **GIVEN** a backup of another instance with 5 bookings
- **WHEN** its bookings section is restored twice with "prefer system"
- **THEN** the instance has exactly 5 more bookings

#### Scenario: User matched by email
- **GIVEN** a backup of another instance with user "jdoe@example.org" and this instance has an account with "JDoe@example.org"
- **WHEN** the users section is restored
- **THEN** no second account is created

#### Scenario: Another stocktaking is open
- **GIVEN** a backup with an open stocktaking that was discarded since, and another open stocktaking
- **WHEN** the materials section is restored with "prefer system"
- **THEN** only the other stocktaking exists, with its counts
