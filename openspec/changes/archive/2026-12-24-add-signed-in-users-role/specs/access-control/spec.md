## RENAMED Requirements

- FROM: `### Requirement: Built-in administrator role`
- TO: `### Requirement: Built-in roles`

## MODIFIED Requirements

### Requirement: Role assignment
A role SHALL be assigned to zero or more users. A user SHALL hold zero or more roles. A user's permissions SHALL be the union of the permissions of all roles they hold, including `Signed-in users`.

#### Scenario: Union of permissions
- **GIVEN** role "A" with "Manage opening hours" and role "B" with "Manage roles"
- **WHEN** a user holds "A" and "B"
- **THEN** the user has both permissions

#### Scenario: No roles
- **GIVEN** `Signed-in users` holds no permission
- **WHEN** a signed-in user holds no other role
- **THEN** the user has no permission

#### Scenario: No assigned role
- **GIVEN** `Signed-in users` holds "Book resources"
- **WHEN** a signed-in user holds no other role
- **THEN** the user has exactly "Book resources"


### Requirement: Built-in roles
The roles `Administrator` and `Signed-in users` SHALL always exist. Their names SHALL NOT be changed and they SHALL NOT be deleted. `Administrator` SHALL hold every permission of the catalog, including permissions added later; its permissions SHALL NOT be changed. Every signed-in user SHALL hold `Signed-in users`, visitors who are not signed in SHALL NOT; it SHALL start without permissions, its permissions SHALL be changed like those of other roles, and members SHALL NOT be added or removed.

#### Scenario: New permission
- **WHEN** a release adds a permission to the catalog
- **THEN** members of `Administrator` have it without any change to the role

#### Scenario: Delete rejected
- **WHEN** someone tries to delete or rename `Administrator`
- **THEN** the change is rejected

#### Scenario: Book without an assigned role
- **GIVEN** `Signed-in users` holds "Book resources"
- **AND** "Laser cutter" is bookable by all signed-in users
- **AND** "anna" registered a local account and holds no other role
- **WHEN** "anna" books "Laser cutter" for herself
- **THEN** the booking is saved

#### Scenario: Restricted resource stays restricted
- **GIVEN** `Signed-in users` holds "Book resources"
- **AND** "Laser cutter" is restricted to role "Laser"
- **WHEN** "anna", who does not hold "Laser", books "Laser cutter" for herself
- **THEN** the booking is rejected

#### Scenario: New account through OIDC
- **GIVEN** `Signed-in users` holds "View bookings"
- **WHEN** "jdoe" signs in through OIDC for the first time and another account exists
- **THEN** "jdoe" has "View bookings"

#### Scenario: Default without permission
- **WHEN** a new installation is set up or an existing one is updated
- **THEN** `Signed-in users` exists and holds no permission

#### Scenario: Visitor not signed in
- **GIVEN** `Signed-in users` holds "View bookings"
- **WHEN** a visitor who is not signed in opens `/bookings`
- **THEN** the sign-in page is shown

#### Scenario: Changes to the role for signed-in users rejected
- **WHEN** someone tries to delete or rename `Signed-in users`, or to add or remove a member
- **THEN** the change is rejected
