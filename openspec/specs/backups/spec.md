# backups Specification

## Purpose

Backups of Slotter's data in a versioned file format: selected sections, scheduled and one-time backups, retention, encrypted download, and restoring all or part of a backup into the same or another instance with a preview and conflict handling.

## Requirements

### Requirement: Backup permissions
The system SHALL define the permissions "Manage backups" (list, create, download and delete backups) and "Restore backups" (preview and run a restore). Only holders SHALL perform these actions. The built-in administrator role SHALL have both.

#### Scenario: Create without permission
- **GIVEN** "jdoe" holds every permission but not "Manage backups"
- **WHEN** "jdoe" creates a backup
- **THEN** the backup is rejected and no file is stored

#### Scenario: Restore without permission
- **GIVEN** "jdoe" holds every permission but not "Restore backups"
- **WHEN** "jdoe" restores a stored backup
- **THEN** the restore is rejected and no data is changed

### Requirement: Backup sections
A backup SHALL hold one or more of these sections: resources (with groups, options, opening hours and booking fields), roles (with permissions), users (with attributes, role memberships and external sign-in links), budgets, bookings (with history, field answers and payments), wallets, blocks, events (with registrations, questions, history and event templates), announcements, customized email templates, wiki, projects, event log. Every kind of stored data SHALL belong to a section.

#### Scenario: Selected sections only
- **WHEN** a backup of the sections resources and roles is created
- **THEN** the backup contains these two sections and no users or bookings

#### Scenario: Email templates section
- **GIVEN** the German "Invitation" template is customized
- **WHEN** a backup of the section email templates is restored on another system
- **THEN** the German "Invitation" template is customized there with the same subject, body and action label

#### Scenario: Event templates in the events section
- **GIVEN** the template "Laser cutter introduction"
- **WHEN** a backup of the section events is restored on another system
- **THEN** the template "Laser cutter introduction" exists there with the same values

#### Scenario: Budgets section
- **GIVEN** the budget "Drone prototype" with members and history
- **WHEN** a backup of the section budgets is restored on another system
- **THEN** "Drone prototype" exists there with the same members and history

#### Scenario: Wallets section
- **GIVEN** the wallet of "jdoe" with a credit and a payment for a booking
- **WHEN** a backup of the section wallets is restored on another system
- **THEN** the wallet of "jdoe" there has the same transactions and balance

#### Scenario: Wiki section
- **GIVEN** the page "Laser cutter safety" with two versions, under the resource "Laser cutter"
- **WHEN** a backup of the section wiki is restored on another system
- **THEN** "Laser cutter safety" exists there with both versions under the resource "Laser cutter"

#### Scenario: Projects section
- **GIVEN** the project "Laser-cut box" with members "jdoe" and "anna", one bill of materials item, two versions and its rebuild "Laser-cut box v2"
- **WHEN** a backup of the section projects is restored on another system
- **THEN** "Laser-cut box" exists there with both members, the item, both versions and "Laser-cut box v2" is its rebuild

### Requirement: Section dependencies
Selecting a section SHALL also select the sections its records refer to: resources need roles; users need roles; budgets need users; bookings need users, resources and budgets; blocks need resources; events need users, resources and budgets; wallets need users, bookings and events; announcements need roles; wiki needs roles, users and resources; projects need users. This SHALL apply when creating and when restoring.

#### Scenario: Bookings pull in users and resources
- **WHEN** a backup of the section bookings is created
- **THEN** the backup contains the sections bookings, users, resources, budgets and roles

### Requirement: Event log optional
The event log section SHALL NOT be selected by default. When restored, event log entries SHALL only be added if missing; existing entries SHALL NOT be changed or deleted, and entries older than `EventLog:RetentionDays` SHALL be skipped.

#### Scenario: Old entries skipped
- **GIVEN** a backup with event log entries 10 and 100 days old and retention of 90 days
- **WHEN** the event log section is restored
- **THEN** only the 10-day-old entry is added

### Requirement: Secrets in backups
Password hashes, external sign-in links and calendar subscription links SHALL be part of the users section unless the backup is created with "without passwords and sign-in links". Restoring users from such a backup SHALL keep the passwords, sign-in links and subscription links of existing accounts and create new accounts without them. Configuration values (connection strings, email, LDAP and OpenID Connect settings) SHALL never be part of a backup.

#### Scenario: Backup without passwords
- **GIVEN** a backup of users created without passwords and sign-in links
- **WHEN** it is restored into an instance without "jdoe"
- **THEN** "jdoe" exists and cannot sign in with a password until one is set

#### Scenario: Subscription link left out
- **GIVEN** "jdoe" has a subscription link
- **AND** a backup of users created without passwords and sign-in links
- **WHEN** it is restored into an instance without "jdoe"
- **THEN** "jdoe" exists and has no subscription link

### Requirement: Consistent content
A backup SHALL reflect the data at one point in time: changes made while it is being written SHALL either be fully included or not at all.

#### Scenario: Booking created during a backup
- **GIVEN** a backup is being written
- **WHEN** a booking is created at the same time
- **THEN** the backup contains the booking with its user and resource, or does not contain it

### Requirement: Backup file format
A backup SHALL be one file: a compressed archive with a manifest (format version, Slotter version, instance, creation time, kind, sections, record count and checksum per section) and one file of JSON records per section. The format SHALL be documented. Restoring SHALL reject a file whose checksums do not match.

#### Scenario: Damaged file
- **GIVEN** a backup file with a changed section
- **WHEN** it is restored
- **THEN** the restore is rejected with "The backup file is damaged" and no data is changed

### Requirement: Format versions
A backup with a newer format version than the running Slotter supports SHALL be rejected with a message naming both versions. A backup with an older format version SHALL be upgraded step by step during the restore.

#### Scenario: Newer format
- **WHEN** a backup with a newer format version is restored
- **THEN** the restore is rejected with a message naming its format version and the supported one

### Requirement: Backup storage
Backups SHALL be stored in the directory `Backups:Directory` (default `Data/backups`). The system SHALL list the stored backups with time, size, kind (one-time, scheduled, before restore, uploaded), sections and Slotter version. An unwritable directory SHALL fail the backup.

#### Scenario: One-time backup stored
- **WHEN** an authorized user creates a backup
- **THEN** the backup is listed with kind "one-time" and its sections

### Requirement: Scheduled backups
Holders of "Manage backups" SHALL set the backup schedule: off (default), every N hours (1–24), daily at a time, or weekly on a weekday at a time, in the local time of the installation. The schedule SHALL also hold the sections (default: all but the event log) and whether passwords and sign-in links are left out. At each scheduled time the system SHALL create a backup of kind "scheduled" with these settings. Changes SHALL apply without restart.

#### Scenario: Daily backup
- **GIVEN** the schedule "daily at 03:00"
- **WHEN** it is 03:00
- **THEN** a backup of kind "scheduled" is stored

#### Scenario: Schedule off
- **GIVEN** the schedule is off
- **WHEN** a day passes
- **THEN** no backup of kind "scheduled" is stored

#### Scenario: Invalid interval
- **WHEN** an authorized user saves the schedule "every 0 hours"
- **THEN** the change is rejected with "Enter a number of hours from 1 to 24" and the schedule is unchanged

#### Scenario: Change without permission
- **GIVEN** "jdoe" holds every permission but not "Manage backups"
- **WHEN** "jdoe" saves the schedule "daily at 03:00"
- **THEN** the change is rejected and the schedule is unchanged

### Requirement: One scheduled run across instances
When several instances of Slotter share a database, each scheduled time SHALL produce exactly one backup.

#### Scenario: Two instances
- **GIVEN** two instances share a database and the schedule is "daily at 03:00"
- **WHEN** it is 03:00
- **THEN** one scheduled backup is stored

### Requirement: Retention
With the schedule, holders of "Manage backups" SHALL set the retention: keep the newest N scheduled backups (1–1000, default 14) and, optionally, delete backups of any kind older than N days (1–3650). The system SHALL apply it after each scheduled backup and when the settings are saved. The newest successful backup SHALL never be deleted.

#### Scenario: Keep the last backups
- **GIVEN** retention "keep 3" and 3 scheduled backups
- **WHEN** a fourth scheduled backup is created
- **THEN** the oldest scheduled backup is deleted and 3 remain

#### Scenario: Newest backup kept
- **GIVEN** retention "delete after 7 days" and the only backup is 10 days old
- **WHEN** a scheduled backup fails
- **THEN** the 10-day-old backup still exists

### Requirement: Failed backups recorded
A failed backup SHALL leave no file and SHALL be recorded in the event log with its kind and the reason.

#### Scenario: Directory not writable
- **GIVEN** the backup directory is not writable
- **WHEN** a scheduled backup runs
- **THEN** the event log contains a failed backup with the reason

### Requirement: Delete a backup
Holders of "Manage backups" SHALL be able to delete a stored backup.

#### Scenario: Backup deleted
- **WHEN** an authorized user deletes a stored backup
- **THEN** the backup is no longer listed and its file is gone

### Requirement: Encrypted download
A stored backup SHALL be downloadable as is or encrypted with a password of at least 12 characters. The encrypted file SHALL protect content and integrity with authenticated encryption and a key derived from the password with a slow key derivation; its format SHALL be documented.

#### Scenario: Short password
- **WHEN** a backup is downloaded encrypted with the password "short"
- **THEN** the download is rejected with "The password must have at least 12 characters"

#### Scenario: Wrong password on restore
- **GIVEN** a backup downloaded encrypted with a password
- **WHEN** it is uploaded for a restore with another password
- **THEN** the restore is rejected with "Wrong password or damaged file" and no data is changed

### Requirement: Restore source
A restore SHALL use a stored backup or an uploaded file, plain or encrypted, up to `Backups:MaxUploadMegabytes` (default 1024). An uploaded file SHALL be stored as a backup of kind "uploaded". The user SHALL choose the sections to restore from those in the backup.

#### Scenario: Restore part of a backup
- **GIVEN** a backup with all sections
- **WHEN** only the section blocks is restored
- **THEN** blocks, resources and roles are restored and users and bookings are unchanged

### Requirement: Record matching
A restore SHALL match each record to an existing record: by its ID if the backup is from the same instance; otherwise by an earlier restore of the same record; otherwise users by email or external sign-in, roles, resources, resource groups, options and opening hours by name (case-insensitive). Unmatched records SHALL be new. Restoring the same backup twice SHALL NOT create duplicates.

#### Scenario: Restore into another instance twice
- **GIVEN** a backup of another instance with 5 bookings
- **WHEN** its bookings section is restored twice with "prefer system"
- **THEN** the instance has exactly 5 more bookings

#### Scenario: User matched by email
- **GIVEN** a backup of another instance with user "jdoe@example.org" and this instance has an account with "JDoe@example.org"
- **WHEN** the users section is restored
- **THEN** no second account is created

### Requirement: Restore preview
Before a restore, the system SHALL report per section how many records are new, identical, conflicting (matched but different) and only in the system, and list conflicting records with their changed fields, without changing data. The preview SHALL show the creation time of the backup and warn that data deleted since then, including by data cleanup, will come back.

#### Scenario: Preview does not change data
- **GIVEN** a backup in which "Laser cutter" has 2 instances and the system has 3
- **WHEN** the resources section is previewed
- **THEN** "Laser cutter" is listed as conflicting with the field instances and still has 3 instances

### Requirement: Conflict strategy
Per section, the user SHALL choose "prefer backup" (conflicting records take the backup's values) or "prefer system" (they stay), default "prefer system". New records SHALL always be added.

#### Scenario: Prefer backup
- **GIVEN** a backup in which "Laser cutter" has 2 instances and the system has 3
- **WHEN** the resources section is restored with "prefer backup"
- **THEN** "Laser cutter" has 2 instances

#### Scenario: Deleted resource restored
- **GIVEN** a backup with "Laser cutter" and its 4 bookings, and "Laser cutter" was deleted since
- **WHEN** the sections resources and bookings are restored with "prefer system"
- **THEN** "Laser cutter" exists again with its 4 bookings and other resources are unchanged

### Requirement: Records only in the system
Per section, the user SHALL choose to keep records that are only in the system (merge, default) or delete them (replace). Deleting a record SHALL delete the data that belongs to it (e.g. a resource's bookings) and SHALL send no emails. The event log section SHALL always keep them.

#### Scenario: Replace a section
- **GIVEN** the system has a block that is not in the backup
- **WHEN** the blocks section is restored with "delete"
- **THEN** that block no longer exists

### Requirement: All-or-nothing restore
A restore SHALL change data only if all selected sections succeed. If any record cannot be restored, no data SHALL be changed and the error SHALL name the section and record.

#### Scenario: Failure in one section
- **GIVEN** a restore of resources and bookings where one booking cannot be restored
- **WHEN** the restore runs
- **THEN** no resource or booking is changed and the error names the booking

### Requirement: Backup before restore
Before changing data, a restore SHALL create a backup of kind "before restore" with all sections, the event log included. If it fails, the restore SHALL NOT run.

#### Scenario: Safety backup
- **WHEN** a restore runs
- **THEN** a backup of kind "before restore" is listed with a time before the restore

### Requirement: No changes during a restore
While a restore runs, other changes SHALL be rejected with "A restore is running. Try again in a few minutes." and every page SHALL show a maintenance notice.

#### Scenario: Booking during a restore
- **GIVEN** a restore is running
- **WHEN** "jdoe" books "Laser cutter"
- **THEN** the booking is rejected with "A restore is running. Try again in a few minutes."

### Requirement: No lockout by a restore
A restore SHALL be rejected, without changing data, if afterwards no account would be a member of the built-in administrator role, or the restoring user's account would no longer exist or no longer hold "Restore backups".

#### Scenario: Own account would be deleted
- **GIVEN** a backup from before the restoring user's account was created
- **WHEN** the users section is restored with "delete"
- **THEN** the restore is rejected with a message that the own account would be removed

### Requirement: Command line backup and restore
The system SHALL offer the commands `backup` (options: sections, without secrets, output file) and `restore <file>` (options: sections, password file, "prefer backup", "delete"), which run without the web interface, apply all restore rules except those about the restoring user, print a summary and end with a non-zero exit code on failure.

#### Scenario: Disaster recovery
- **GIVEN** an empty instance and a full backup
- **WHEN** the operator runs `restore` with the backup file
- **THEN** all sections are restored and the command ends with exit code 0

### Requirement: Backup events
Creating, downloading, deleting and restoring a backup, changing the schedule or retention, and a failed backup or restore, SHALL be recorded in the event log with the acting user (none for scheduled runs and commands), the backup's file name and, for restores, the record counts per section.

#### Scenario: Download recorded
- **WHEN** an authorized user downloads a backup encrypted
- **THEN** the event log contains a download of that backup by that user, marked as encrypted
