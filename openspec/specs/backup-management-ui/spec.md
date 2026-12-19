# backup-management-ui Specification

## Purpose

The backups page: list of stored backups, creating a one-time backup, download, delete and restore with preview, navigation entry and localization.

## Requirements

### Requirement: Backups page
Users with "Manage backups" or "Restore backups" SHALL see page `/backups` with the stored backups, newest first (time, kind, sections, size, Slotter version), and a summary of the schedule (e.g. "Daily at 03:00, keep 14") or "No scheduled backups". Create, download, delete and the schedule settings SHALL be offered only with "Manage backups", restore only with "Restore backups". Others SHALL get the access denied page.

#### Scenario: List of backups
- **GIVEN** a scheduled backup and a one-time backup
- **WHEN** an authorized user opens `/backups`
- **THEN** both backups are listed with their kind, newest first

#### Scenario: Restore only
- **GIVEN** a user who holds only "Restore backups"
- **WHEN** the user opens `/backups`
- **THEN** the "Create backup" button is not shown

#### Scenario: No permission
- **GIVEN** a user who holds every permission but not "Manage backups" and not "Restore backups"
- **WHEN** the user opens `/backups`
- **THEN** the access denied page is shown

### Requirement: Create a backup
"Create backup" SHALL open a dialog with one checkbox per section (all but the event log checked) and "Without passwords and sign-in links". Sections pulled in by a dependency SHALL be checked and marked "required by …". Creating SHALL add the backup to the list and show "Backup created".

#### Scenario: Dependency shown
- **WHEN** the user checks only bookings in the create dialog
- **THEN** users, resources and roles are checked and marked "required by Bookings"

### Requirement: Schedule settings
"Schedule" SHALL open a form with the frequency (off, every N hours, daily, weekly), time and weekday where needed, the sections (dependencies as when creating), "Without passwords and sign-in links", "Keep the newest N scheduled backups" and "Delete backups older than N days" (optional). Saving SHALL show "Schedule saved" and the next scheduled time.

#### Scenario: Set a weekly schedule
- **GIVEN** it is Monday 09:00
- **WHEN** the user sets the schedule to weekly on Sunday at 02:00 and saves
- **THEN** the page shows "Weekly on Sunday at 02:00" and the next backup on Sunday 02:00

#### Scenario: Time missing
- **WHEN** the user selects daily without a time and saves
- **THEN** the time field shows "Enter a time" and the schedule is unchanged

### Requirement: Download a backup
Each backup SHALL offer "Download" with an optional password (entered twice). Without a password the file SHALL be downloaded as stored; with one, encrypted.

#### Scenario: Passwords differ
- **WHEN** the user enters two different passwords in the download dialog
- **THEN** the message "The passwords do not match" is shown and nothing is downloaded

### Requirement: Delete a backup from the list
Deleting a backup SHALL require confirming a dialog that names the backup's time and states that it cannot be undone.

#### Scenario: Confirmed delete
- **WHEN** the user deletes a backup and confirms
- **THEN** the backup is no longer listed

### Requirement: Restore dialog
"Restore" on a backup, or "Upload and restore" with a file (and a password field for encrypted files), SHALL open a dialog with: section selection (dependencies as when creating), per section "prefer system" or "prefer backup" and "keep" or "delete" records only in the system, and the preview of the current selection (see backups). Changing an option SHALL update the preview.

#### Scenario: Preview counts
- **GIVEN** a backup with 3 blocked times, one of them changed since and one deleted since
- **WHEN** the user opens the restore dialog and selects blocked times
- **THEN** the blocked times row shows 1 new, 1 identical, 1 conflicting

#### Scenario: Conflict details
- **GIVEN** a backup in which "Laser cutter" has 2 instances and the system has 3
- **WHEN** the user opens the conflicts of the resources section
- **THEN** "Laser cutter" is listed with instances 2 in the backup and 3 in the system

### Requirement: Confirm a restore
Running a restore SHALL require confirming a dialog that names the sections, the strategies and the counts, and states that a backup of the current state is created first. If deleting the records only in the system deletes records of other sections, the dialog SHALL name those sections with their counts. After the run the page SHALL show "Restore finished" with the counts per section.

#### Scenario: Cancelled restore
- **WHEN** the user cancels the confirmation
- **THEN** no data is changed and no backup of kind "before restore" is created

#### Scenario: Deletion reaches another section
- **GIVEN** a backup without the resource "Spare printer", which now has 2 bookings
- **WHEN** the user restores only the resources section with "delete" for records only in the system
- **THEN** the confirmation states that bookings (2) are deleted as well

### Requirement: Maintenance notice
While a restore runs, every page SHALL show "Maintenance: a restore is running. Changes are not possible."

#### Scenario: Notice on another page
- **GIVEN** a restore is running
- **WHEN** "jdoe" opens `/book`
- **THEN** the maintenance notice is shown

### Requirement: Backups navigation entry
Under the heading "System", the navigation SHALL show an entry "Backups" only to users with "Manage backups" or "Restore backups".

#### Scenario: Entry visible
- **GIVEN** a user who holds only "Manage backups"
- **WHEN** the user opens `/`
- **THEN** the "Backups" entry is shown

### Requirement: Localized backups page
All texts of the page and its dialogs SHALL be available in English and German.

#### Scenario: German
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/backups`
- **THEN** the page title is "Sicherungen"
