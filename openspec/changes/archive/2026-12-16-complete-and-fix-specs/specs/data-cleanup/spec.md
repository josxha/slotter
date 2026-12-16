## MODIFIED Requirements

### Requirement: Permission to clean up data
The system SHALL define the permission "Clean up data". Only holders SHALL preview or run a cleanup. The accounts section SHALL also require "Manage users", the event log section "View event log". The built-in administrator role SHALL have it.

#### Scenario: Without permission
- **WHEN** a user without "Clean up data" runs a cleanup
- **THEN** the cleanup is rejected and nothing is deleted

#### Scenario: Accounts without "Manage users"
- **GIVEN** "anna" has "Clean up data" but not "Manage users"
- **WHEN** "anna" runs the accounts section
- **THEN** the cleanup is rejected and nothing is deleted

