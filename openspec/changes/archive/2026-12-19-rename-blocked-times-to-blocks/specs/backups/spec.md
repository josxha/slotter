## MODIFIED Requirements

### Requirement: Backup sections
A backup SHALL hold one or more of these sections: resources (with groups, options, opening hours and booking fields), roles (with permissions), users (with attributes, role memberships and external sign-in links), bookings (with history, field answers and payments), blocks, events (with registrations, questions and history), announcements, event log. Every kind of stored data SHALL belong to a section.

#### Scenario: Selected sections only
- **WHEN** a backup of the sections resources and roles is created
- **THEN** the backup contains these two sections and no users or bookings

### Requirement: Section dependencies
Selecting a section SHALL also select the sections its records refer to: resources need roles; users need roles; bookings need users and resources; blocks need resources; events need users and resources; announcements need roles. This SHALL apply when creating and when restoring.

#### Scenario: Bookings pull in users and resources
- **WHEN** a backup of the section bookings is created
- **THEN** the backup contains the sections bookings, users, resources and roles

### Requirement: Restore source
A restore SHALL use a stored backup or an uploaded file, plain or encrypted, up to `Backups:MaxUploadMegabytes` (default 1024). An uploaded file SHALL be stored as a backup of kind "uploaded". The user SHALL choose the sections to restore from those in the backup.

#### Scenario: Restore part of a backup
- **GIVEN** a backup with all sections
- **WHEN** only the section blocks is restored
- **THEN** blocks, resources and roles are restored and users and bookings are unchanged

### Requirement: Records only in the system
Per section, the user SHALL choose to keep records that are only in the system (merge, default) or delete them (replace). Deleting a record SHALL delete the data that belongs to it (e.g. a resource's bookings) and SHALL send no emails. The event log section SHALL always keep them.

#### Scenario: Replace a section
- **GIVEN** the system has a block that is not in the backup
- **WHEN** the blocks section is restored with "delete"
- **THEN** that block no longer exists
