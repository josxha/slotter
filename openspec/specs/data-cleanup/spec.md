# data-cleanup Specification

## Purpose

Manual deletion and anonymization of old data per data type before a cutoff date, so personal data is kept only as long as needed while usage statistics stay.

## Requirements

### Requirement: Permission to clean up data
The system SHALL define the permission "Clean up data". Only holders SHALL preview or run a cleanup. The accounts section SHALL also require "Manage users", the event log section "View event log". The built-in administrator role SHALL have it.

#### Scenario: Without permission
- **WHEN** a user without "Clean up data" runs a cleanup
- **THEN** the cleanup is rejected and nothing is deleted

#### Scenario: Accounts without "Manage users"
- **GIVEN** "anna" has "Clean up data" but not "Manage users"
- **WHEN** "anna" runs the accounts section
- **THEN** the cleanup is rejected and nothing is deleted

### Requirement: Cutoff
Each cleanup SHALL take a cutoff date. It SHALL affect only records whose relevant time is before the start of that date (local time; if the day has no midnight, its first valid time). A cutoff after today SHALL be rejected; for the accounts section a cutoff less than 30 days before today SHALL be rejected.

#### Scenario: Cutoff in the future
- **WHEN** a cleanup is run with tomorrow as cutoff
- **THEN** it is rejected and nothing is deleted

#### Scenario: Recent cutoff for accounts
- **WHEN** the accounts section is run with a cutoff 10 days ago
- **THEN** it is rejected and nothing is deleted

### Requirement: Preview before cleanup
For each section and cutoff, the system SHALL report how many records a cleanup would affect, without changing data. Running the cleanup SHALL report the number of records it affected.

#### Scenario: Preview does not change data
- **GIVEN** 3 bookings ended before the cutoff
- **WHEN** the bookings section is previewed
- **THEN** the count is 3 and the bookings are unchanged

### Requirement: Inactive accounts
The accounts section SHALL delete accounts whose last activity, or creation if they were never active, is before the cutoff. The own account, members of the built-in administrator role and accounts holding a permission the caller lacks SHALL be excluded. The caller SHALL choose to keep (anonymize) or delete owned data, as when deleting an account.

#### Scenario: Inactive account deleted
- **GIVEN** "ben" was last active two years ago and has a past booking
- **WHEN** inactive accounts before one year ago are cleaned up with "keep owned data"
- **THEN** "ben" no longer exists and the booking shows "deleted user"

#### Scenario: Administrator excluded
- **GIVEN** administrator "root" was last active two years ago
- **WHEN** inactive accounts before one year ago are cleaned up
- **THEN** "root" still exists

#### Scenario: Account with more permissions excluded
- **GIVEN** "assistant" holds "Book for others", which the caller lacks, and was last active two years ago
- **WHEN** the caller cleans up inactive accounts before one year ago
- **THEN** "assistant" still exists

### Requirement: Past bookings
The bookings section SHALL affect bookings, including cancelled ones, that ended before the cutoff and do not belong to an event. Mode "anonymize" SHALL remove the user, the booking user, the cancelling and changing user, the note, the attribute values and the history; resources, options, interval, price and status SHALL stay. Mode "delete" SHALL delete the bookings. Already anonymized bookings SHALL NOT count for "anonymize".

#### Scenario: Anonymize a booking
- **GIVEN** a booking of "jdoe" with note "PLA" that ended two years ago
- **WHEN** bookings before one year ago are anonymized
- **THEN** the booking still exists with its resource and interval, shows "deleted user", and has no note, attribute values or history

#### Scenario: Recent booking untouched
- **GIVEN** a booking that ended last week
- **WHEN** bookings before one year ago are deleted
- **THEN** the booking still exists

### Requirement: Past events
The events section SHALL affect events whose period ended before the cutoff, scheduled or cancelled. Mode "anonymize" SHALL remove the user, answers, cancellation reason and all acting users from their registrations (status, fee, payment and completion marks stay) and anonymize their bookings as in the bookings section. Name, description and cancellation reason of the event SHALL stay. Mode "delete" SHALL delete the events with their registrations, history, bookings and blocks.

#### Scenario: Anonymize registrations
- **GIVEN** an event that ended two years ago with a completed registration of "jdoe"
- **WHEN** events before one year ago are anonymized
- **THEN** the event shows one completed registration of "deleted user" without answers

#### Scenario: Anonymize event bookings
- **GIVEN** an event that ended two years ago uses "Laser cutter" with responsible "assistant"
- **WHEN** events before one year ago are anonymized
- **THEN** the event's booking of "Laser cutter" remains and shows "deleted user"

### Requirement: Event log entries
The event log section SHALL delete event log entries that occurred before the cutoff. Automatic retention (see event-log) SHALL stay in effect.

#### Scenario: Old entries deleted
- **GIVEN** event log entries from 10 and 40 days ago
- **WHEN** entries before 30 days ago are cleaned up
- **THEN** only the entry from 10 days ago remains

### Requirement: Cleanup is atomic and recorded
Each cleanup SHALL be atomic: if it fails, nothing SHALL be changed. A successful cleanup SHALL be recorded in the event log as "data cleaned up" with the acting user (none for a run by the system), section, mode, cutoff and count. Cleanups SHALL send no emails.

#### Scenario: Cleanup recorded
- **WHEN** an administrator deletes 4 blocks before 2025-12-01
- **THEN** the event log contains "data cleaned up" naming the administrator, blocks, 2025-12-01 and 4

### Requirement: Past blocks
The blocks section SHALL delete blocks that ended before the cutoff and do not belong to an event.

#### Scenario: Old block
- **GIVEN** a block that ended two years ago
- **WHEN** blocks before one year ago are cleaned up
- **THEN** the block no longer exists

### Requirement: Old material sales
The material sales section SHALL affect sales and internal use, including cancelled ones, recorded before the cutoff. Mode "anonymize" SHALL remove buyer, seller, cancelling user and purpose; materials, quantities, prices and times SHALL stay. Mode "delete" SHALL delete them. Stock and stock history SHALL stay in both modes, without the acting users of the affected sales. Already anonymized sales SHALL NOT count for "anonymize".

#### Scenario: Anonymize a material sale
- **GIVEN** a material sale to "jdoe" from two years ago
- **WHEN** material sales before one year ago are anonymized
- **THEN** the sale still exists with its total and without buyer and seller

#### Scenario: Delete a material sale
- **GIVEN** a material sale to "jdoe" from two years ago
- **WHEN** material sales before one year ago are deleted
- **THEN** the sale no longer exists and the stock is unchanged
