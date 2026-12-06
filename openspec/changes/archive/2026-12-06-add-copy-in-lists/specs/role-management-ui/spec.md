## ADDED Requirements

### Requirement: Copy a role
The role list SHALL offer "copy" for every role that is not built in. It SHALL open the new role form filled with the permissions of that role that the user holds, with a hint if some were left out, and the name followed by "(copy)", without members. Nothing SHALL be saved until the user saves the form.

#### Scenario: Similar role
- **GIVEN** a role "Tutor" with "Book resources" and "View bookings" and three members
- **WHEN** the user chooses "copy", renames it to "Senior tutor" and saves
- **THEN** "Senior tutor" exists with the same permissions and no members

#### Scenario: Permission the user does not hold
- **GIVEN** a role "Office" with "Manage users" and "View bookings", and a user with "Manage roles" and "View bookings" but not "Manage users"
- **WHEN** the user chooses "copy" on "Office"
- **THEN** the form has only "View bookings" selected and shows that some permissions were not copied
