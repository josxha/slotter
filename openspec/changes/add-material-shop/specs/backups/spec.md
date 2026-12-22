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
