## MODIFIED Requirements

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

### Requirement: Cleanup is atomic and recorded
Each cleanup SHALL be atomic: if it fails, nothing SHALL be changed. A successful cleanup SHALL be recorded in the event log as "data cleaned up" with the acting user (none for a run by the system), section, mode, cutoff and count. Cleanups SHALL send no emails.

#### Scenario: Cleanup recorded
- **WHEN** an administrator deletes 4 blocks before 2025-12-01
- **THEN** the event log contains "data cleaned up" naming the administrator, blocks, 2025-12-01 and 4

## REMOVED Requirements

### Requirement: Past blocked times
**Reason**: Replaced by "Past blocks" to rename scenarios to the term "block".
**Migration**: See "Past blocks"; the rules are unchanged.

## ADDED Requirements

### Requirement: Past blocks
The blocks section SHALL delete blocks that ended before the cutoff and do not belong to an event.

#### Scenario: Old block
- **GIVEN** a block that ended two years ago
- **WHEN** blocks before one year ago are cleaned up
- **THEN** the block no longer exists
