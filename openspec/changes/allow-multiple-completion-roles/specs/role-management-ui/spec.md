## MODIFIED Requirements

### Requirement: Manage members of a role
The role form SHALL list the role's members (user name, full name, email) and allow adding users found by a search over user name, first name, last name and email, with first and last name searchable together, case-insensitive including umlauts. Removing a member SHALL require confirming a dialog that names the user and the role. Users who may not change the members of the role (see access-control) SHALL see the members without add and remove actions and a hint.

#### Scenario: Add a member by full name
- **GIVEN** user "jdoe" with name "Jane Doe"
- **WHEN** the user searches "jane doe" in the role "Student assistant" and selects the result
- **THEN** "jdoe" is a member of "Student assistant" and a success message is shown

#### Scenario: Search excludes members
- **WHEN** the user searches for a user who already holds the role
- **THEN** that user is not offered as a result

#### Scenario: Confirm member removal
- **WHEN** the user removes "jdoe" from "Student assistant" and confirms the dialog
- **THEN** "jdoe" no longer holds the role

#### Scenario: Cancel member removal
- **WHEN** the user removes "jdoe" and cancels the dialog
- **THEN** "jdoe" still holds the role

#### Scenario: Non-administrator opens Administrator
- **GIVEN** a user who holds "Manage roles" but not `Administrator`
- **WHEN** the user opens `Administrator`
- **THEN** the members are listed without add and remove actions and a hint states that only administrators can change them

#### Scenario: Role not held
- **GIVEN** "Plotter" is restricted to role "Plotter" and a user holds "Manage roles" but not "Plotter" and is not a member of `Administrator`
- **WHEN** the user opens the role "Plotter"
- **THEN** the members are listed without add and remove actions and a hint states that only members of the role can change them

#### Scenario: Last administrator
- **GIVEN** `Administrator` has one member
- **WHEN** the user tries to remove that member
- **THEN** the rejection message is shown and the member remains
