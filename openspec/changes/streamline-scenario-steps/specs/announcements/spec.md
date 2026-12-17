## MODIFIED Requirements

### Requirement: Audience
The audience SHALL be one of "Everyone" (also visitors who are not signed in), "All signed-in users" or "Selected roles". With "Selected roles", at least one role SHALL be chosen, and the announcement SHALL apply only to holders of one of the roles. Deleting a role SHALL remove it from announcements; an announcement without remaining roles SHALL apply to nobody.

#### Scenario: Roles
- **GIVEN** an announcement for role "Staff"
- **WHEN** "jdoe" without "Staff" and "assistant" with "Staff" open the home page
- **THEN** only "assistant" sees the announcement

#### Scenario: Visitors
- **GIVEN** announcements "Closed on Friday" for everyone and "New resin" for all signed-in users
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** only "Closed on Friday" is shown

#### Scenario: Last role deleted
- **GIVEN** an announcement only for role "Staff"
- **WHEN** role "Staff" is deleted
- **THEN** the announcement applies to nobody
