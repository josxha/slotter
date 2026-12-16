## MODIFIED Requirements

### Requirement: Cleanup is atomic and recorded
Each cleanup SHALL be atomic: if it fails, nothing SHALL be changed. A successful cleanup SHALL be recorded in the event log as "data cleaned up" with the acting user (none for a run by the system), section, mode, cutoff and count. Cleanups SHALL send no emails.

#### Scenario: Cleanup recorded
- **WHEN** an administrator deletes 4 blocked times before 2025-12-01
- **THEN** the event log contains "data cleaned up" naming the administrator, blocked times, 2025-12-01 and 4

