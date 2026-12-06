## ADDED Requirements

### Requirement: Copy a role
The role list SHALL offer "copy" for every role that is not built in. It SHALL open the new role form filled with the permissions of that role and the name followed by "(copy)", without members. Nothing SHALL be saved until the user saves the form; the rules for passing on permissions SHALL apply as for a new role.

#### Scenario: Similar role
- **GIVEN** a role "Tutor" with "Book resources" and "View bookings" and three members
- **WHEN** the user chooses "copy", renames it to "Senior tutor" and saves
- **THEN** "Senior tutor" exists with the same permissions and no members
